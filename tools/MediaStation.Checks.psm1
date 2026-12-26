<#
    Helpers shared by the tools/check-* scripts (story 7.30): one merged version of each instead of a copy per script.

    Import before the first call to one of these functions:

        Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking

    Per-script state comes in once through Set-CheckContext (it merges, so a later call changes one key), through explicit
    parameters, or through callback scriptblocks; the module never reads a variable of its caller. A callback is a script
    block of the calling script, so it runs with that script's variables and functions:

        Set-CheckContext -LogsDir $LogsDir -EvidenceDir $evidenceDir -EvidenceJsonl $evidenceJsonl -LockPath $lockPath `
            -LockWaitMinutes $LockWaitMinutes -OnProblem { param($Message) $problems.Add($Message) } `
            -Foreground { Get-Foreground } -Geometry { param($Window) Get-Geometry -Window $Window } `
            -ProfileProcesses { Get-ProfileProcesses -ProfileDir $profileDir }

    Windows PowerShell 5.1 and PowerShell 7. Nothing here calls `exit`: Wait-ForegroundLock returns its reason and the caller
    decides (`$r = Wait-ForegroundLock; if ($r) { Stop-CouldNotRun $r }`).

    A check keeps the results of its steps in one record (ticket backlog-47, DW-452): $stepRecord = New-StepRecord -Problems $problems, then Add-StepBegin or Start-StepPart,
    Complete-StepPart, Add-StepFailure, Save-StepResult and Get-StepPartResult; the finally of a check calls Invoke-RunCleanup with its cleanup actions (one try for each action).
    No check writes a result or a mark by hand, and none has a finally that cleans up outside Invoke-RunCleanup (the rule step-seam-copies of tools/check-checks-module.ps1).
    A live check refuses to run outside tools/live-run.ps1 (ticket 6.13, AD-21): Test-UnderRunner prints STEP <id> COULD-NOT-RUN not-under-runner for each
    step and returns $false, and the check exits 2. The first statement after $Steps is
    `if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }`.
#>

# Every caller runs with 'Stop', and a module does not inherit the caller's preference.
$ErrorActionPreference = 'Stop'

if (-not ('MediaStationChecks.Native' -as [type])) {
    Add-Type -Namespace MediaStationChecks -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
'@
}

# A separate type from MediaStationChecks.Native (ticket 11.21): an older module in the same session may have defined Native without GetClassNameW,
# and the -as [type] guard would then hide this member.
if (-not ('MediaStationChecks.WindowClassNative' -as [type])) {
    Add-Type -Namespace MediaStationChecks -Name WindowClassNative -MemberDefinition @'
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);
'@
}

# A separate type again (ticket 6.10, AD-21): the idle check reads four Win32 values, and an older module in the same session may define IdleNative without them.
# Each read returns a plain number: the idle time is counted in C# on a uint, so the wrap of the tick counter after 49.7 days gives no negative number.
if (-not ('MediaStationChecks.IdleNative' -as [type])) {
    Add-Type -Namespace MediaStationChecks -Name IdleNative -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
[StructLayout(LayoutKind.Sequential)] public struct XINPUT_STATE { public uint dwPacketNumber; public ushort wButtons; public byte bLeftTrigger; public byte bRightTrigger; public short sThumbLX; public short sThumbLY; public short sThumbRX; public short sThumbRY; }
[DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
[DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
[DllImport("powrprof.dll")] private static extern int CallNtPowerInformation(int level, IntPtr input, uint inputLength, out uint output, uint outputLength);
[DllImport("xinput1_4.dll")] private static extern uint XInputGetState(uint index, out XINPUT_STATE state);
// Milliseconds since the last input of the session, or -1 when the call fails.
public static long InputIdleMs() {
    LASTINPUTINFO info = new LASTINPUTINFO();
    info.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
    if (!GetLastInputInfo(ref info)) { return -1; }
    return (long)((uint)Environment.TickCount - info.dwTime);
}
// QUERY_USER_NOTIFICATION_STATE (1 = not present, 2 = busy, 3 = full-screen D3D, 4 = presentation mode, 5 = accepts notifications, 6 = quiet time, 7 = app), or -1 when the call fails.
public static int NotificationState() {
    int state;
    return SHQueryUserNotificationState(out state) == 0 ? state : -1;
}
// 1 when ES_DISPLAY_REQUIRED (0x2) of SystemExecutionState (level 16) is set, 0 when it is not, -1 when the call fails.
public static int DisplayRequired() {
    uint state;
    if (CallNtPowerInformation(16, IntPtr.Zero, 0, out state, 4) != 0) { return -1; }
    return (state & 0x2) != 0 ? 1 : 0;
}
// dwPacketNumber of one pad slot, -1 for ERROR_DEVICE_NOT_CONNECTED (1167), -2 for any other error. Throws DllNotFoundException without xinput1_4.dll.
public static long XInputPacket(int slot) {
    XINPUT_STATE state;
    uint error = XInputGetState((uint)slot, out state);
    if (error == 0) { return (long)state.dwPacketNumber; }
    return error == 1167 ? -1 : -2;
}
'@
}

$script:Native = [MediaStationChecks.Native]
$script:Utf8 = New-Object System.Text.UTF8Encoding $false
$script:Context = @{
    LogsDir = ''
    EvidenceDir = ''
    EvidenceJsonl = ''
    LockPath = (Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock')
    LockWaitMinutes = 240
    NoteFile = ''
    OnProblem = $null
    Foreground = $null
    Geometry = $null
    ProfileProcesses = $null
}

function Set-CheckContext {
    # Merges: only the bound parameters change, so a later call can set one key.
    param(
        [string]$LogsDir,
        [string]$EvidenceDir,
        [string]$EvidenceJsonl,
        [string]$LockPath,
        [int]$LockWaitMinutes,
        [string]$NoteFile,
        [scriptblock]$OnProblem,
        [scriptblock]$Foreground,
        [scriptblock]$Geometry,
        [scriptblock]$ProfileProcesses
    )
    foreach ($key in $PSBoundParameters.Keys) { $script:Context[$key] = $PSBoundParameters[$key] }
}

function Note {
    param([string]$Message)
    $line = '{0} {1}' -f [DateTimeOffset]::UtcNow.ToString('HH:mm:ss.fff', [System.Globalization.CultureInfo]::InvariantCulture), $Message
    # UTF-8 without BOM in both editions: Add-Content -Encoding UTF8 starts a new file with a BOM in Windows PowerShell 5.1 (DW-141).
    # A relative NoteFile is resolved against the PowerShell location, as Add-Content did, not the process directory.
    if (-not [string]::IsNullOrEmpty($script:Context.NoteFile)) {
        $notePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath([string]$script:Context.NoteFile)
        [System.IO.File]::AppendAllText($notePath, $line + [Environment]::NewLine, $script:Utf8)
    }
    Write-Host $line
}

function Wait-For {
    # One last look after the deadline: a slow condition must not turn a late success into a timeout.
    param([scriptblock]$Condition, [double]$Seconds = 10, [string]$What = '')
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($Seconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 100
    }
    if (& $Condition) { return $true }
    if ($What.Length -gt 0) { Write-Host "timeout: $What" }
    return $false
}

function Read-LogLines {
    param([string]$Path)
    $stream = [System.IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
    return , ([string[]]($text -split "`n"))
}

function Get-RunEntries {
    # The run's start line is in the newest log file or, after a UTC midnight, in the one before it (DW-92): then the
    # entries are the older file from the start line on, followed by the whole newest file. At most 2 files are read,
    # because a check run never spans two midnights. -Path names the files instead (oldest first).
    # The run ends at the `start` of another pid: the log has no pid on other lines, and a killed run has no end marker.
    # -ThroughOtherStarts (check-smoke): the run ends at its own `stop` instead. A later `start` is another process and the
    # next `stop` is that process's, so a rejected second instance does not end the run; the lines of such a nested
    # start...stop stay in it, and a process that died without `stop` makes the run longer, never shorter.
    # -Raw returns the lines instead of parsed entries. The start line is always included.
    param(
        [int]$ProcessId,
        [string]$Msg = '',
        [string]$LogsDir = '',
        [string[]]$Path = @(),
        [switch]$ThroughOtherStarts,
        [switch]$Raw
    )
    if ($Path.Count -gt 0) { $files = @($Path) }
    else {
        if ($LogsDir.Length -eq 0) { $LogsDir = [string]$script:Context.LogsDir }
        $files = @(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2 | ForEach-Object { $_.FullName })
        if ($files.Count -eq 0) { throw "no mediastation-*.jsonl in $LogsDir" }
    }

    $startPattern = '"msg":"start".*"pid":(\d+)'
    $lines = @()
    $startAt = -1
    for ($f = $files.Count - 1; $f -ge 0 -and $startAt -lt 0; $f--) {
        $fileLines = Read-LogLines -Path $files[$f]
        for ($i = $fileLines.Count - 1; $i -ge 0; $i--) {
            if ($fileLines[$i] -match $startPattern -and [int]$Matches[1] -eq $ProcessId) { $startAt = $i; break }
        }
        $lines = @($fileLines) + @($lines)
    }

    $result = New-Object System.Collections.Generic.List[object]
    if ($startAt -lt 0) { return $result.ToArray() }
    $others = 0
    for ($i = $startAt; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line.Trim().Length -eq 0) { continue }
        $ends = $false
        if ($i -gt $startAt) {
            if ($ThroughOtherStarts) {
                if ($line.Contains('"msg":"start"')) { $others++ }
                elseif ($line.Contains('"msg":"stop"')) {
                    if ($others -eq 0) { $ends = $true } else { $others-- }
                }
            }
            elseif ($line -match $startPattern -and [int]$Matches[1] -ne $ProcessId) { break }
        }
        # The `msg` prefilter keeps polling cheap: only the wanted lines go through ConvertFrom-Json.
        if ($Msg.Length -eq 0 -or $line.Contains('"msg":"' + $Msg + '"')) {
            if ($Raw) { $result.Add($line) }
            else { try { $result.Add(($line | ConvertFrom-Json)) } catch { } }
        }
        if ($ends) { break }
    }
    return $result.ToArray()
}

function Add-Jsonl {
    # UTF-8 without BOM: Add-Content in Windows PowerShell writes ANSI and mangles non-ASCII paths.
    param([object]$Record, [string]$Path = '')
    if ($Path.Length -eq 0) { $Path = [string]$script:Context.EvidenceJsonl }
    [System.IO.File]::AppendAllText($Path, ($Record | ConvertTo-Json -Compress -Depth 8) + "`n", $script:Utf8)
}

function Test-DefaultExtendedKey {
    param([int]$Vk)
    return @(0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E) -contains $Vk
}

function Send-Key {
    # Without -Extended the navigation keys (PageUp..Down arrow, Insert, Delete) get the extended flag.
    param([byte]$Vk, [int]$HoldMs = 60, [bool]$Extended = $false)
    if (-not $PSBoundParameters.ContainsKey('Extended')) { $Extended = Test-DefaultExtendedKey -Vk $Vk }
    $flags = if ($Extended) { 1 } else { 0 }
    $script:Native::keybd_event($Vk, 0, $flags, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds $HoldMs
    $script:Native::keybd_event($Vk, 0, ($flags -bor 2), [UIntPtr]::Zero)
}

function Set-Front {
    param([Alias('Hwnd')][IntPtr]$Handle)
    if ($script:Native::IsIconic($Handle)) { [void]$script:Native::ShowWindow($Handle, 9) }
    # No Alt tap when it is already on top: the tap would reach the page as a key.
    if ($script:Native::GetForegroundWindow() -eq $Handle) { return }
    $script:Native::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
    $script:Native::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    [void]$script:Native::SetForegroundWindow($Handle)
}

function Stop-Profile {
    # Each root of the profile (no --type=) with its tree, then up to 10 s until none is left.
    param([scriptblock]$ProfileProcesses = $null)
    if ($null -eq $ProfileProcesses) { $ProfileProcesses = $script:Context.ProfileProcesses }
    if ($null -eq $ProfileProcesses) { throw 'Stop-Profile: no ProfileProcesses callback (Set-CheckContext -ProfileProcesses).' }
    foreach ($root in @(& $ProfileProcesses | Where-Object { $_.CommandLine -notmatch '--type=' })) {
        # Windows PowerShell turns native stderr into a terminating error under 'Stop'; a child that is already exiting
        # makes taskkill /T print "could not be terminated", which is not a failure here.
        & {
            $ErrorActionPreference = 'Continue'
            try { & taskkill.exe /PID $root.ProcessId /T /F 2>&1 | Out-Null } catch { }
        }
    }
    [void](Wait-For -Seconds 10 -Condition { @(& $ProfileProcesses).Count -eq 0 })
}

function Get-ProfileProcesses {
    # The browser processes (msedge.exe, chrome.exe) whose command line holds --user-data-dir=<ProfileDir>, quotes removed, wildcard match.
    # One definition for the check-browserhost-* scripts (ticket backlog-21): the copy in each of them took the script's $profileDir, so the
    # directory is a parameter now. The scripts of other epics keep their own, stricter copy, which shadows this one in their scope.
    # -Processes is the seam of the module's self-test: objects with a CommandLine in place of the CIM query (only when given, also as $null).
    # -ProfileDir is required, but not [Parameter(Mandatory)]: a bare call in a console host started without -NonInteractive would stop on a
    # prompt for the value in the middle of an unattended run. It throws instead; an empty or blank directory would match every browser.
    param([string]$ProfileDir, [object[]]$Processes)
    if ([string]::IsNullOrWhiteSpace($ProfileDir)) { throw 'Get-ProfileProcesses: -ProfileDir is required and must not be empty.' }
    if (-not $PSBoundParameters.ContainsKey('Processes')) { $Processes = @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe' OR Name='chrome.exe'") }
    return @($Processes | Where-Object { $_.CommandLine -and $_.CommandLine.Replace('"', '') -like "*--user-data-dir=$ProfileDir*" })
}

function Save-Evidence {
    # A screenshot of the whole virtual screen and one record in the evidence file. Physical pixels for the capture only
    # (-4 = per monitor v2): an unaware process on a 200% screen gets the top left quarter (DW-76, DW-120).
    param([string]$Stage, [IntPtr]$Window = [IntPtr]::Zero, [hashtable]$Extra = @{}, [string]$Shot = '', [switch]$PassThru)
    if ($Shot.Length -eq 0) { $Shot = $Stage }
    $png = Join-Path ([string]$script:Context.EvidenceDir) ('{0}.png' -f $Shot)
    $dpiBefore = [IntPtr]::Zero
    try {
        $dpiBefore = $script:Native::SetThreadDpiAwarenessContext([IntPtr](-4))
        Add-Type -AssemblyName System.Drawing -ErrorAction Stop
        $left = $script:Native::GetSystemMetrics(76); $top = $script:Native::GetSystemMetrics(77)
        $width = $script:Native::GetSystemMetrics(78); $height = $script:Native::GetSystemMetrics(79)
        $bitmap = New-Object System.Drawing.Bitmap($width, $height)
        try {
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try { $graphics.CopyFromScreen($left, $top, 0, 0, (New-Object System.Drawing.Size($width, $height))) } finally { $graphics.Dispose() }
            $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally { $bitmap.Dispose() }
    }
    catch {
        $message = "${Stage}: screenshot failed: $($_.Exception.Message)"
        if ($null -ne $script:Context.OnProblem) { & $script:Context.OnProblem $message } else { Note "  PROBLEM: $message" }
        $png = $null
    }
    finally { if ($dpiBefore -ne [IntPtr]::Zero) { [void]$script:Native::SetThreadDpiAwarenessContext($dpiBefore) } }

    $foreground = $null
    if ($null -ne $script:Context.Foreground) { $foreground = & $script:Context.Foreground }
    # iconic and visible always (false for a zero or dead window), as most copies wrote them (restart's left them out for
    # a zero window); the rest only with a window.
    $alive = ($Window -ne [IntPtr]::Zero) -and $script:Native::IsWindow($Window)
    $record = [ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; screenshot = $png; foreground = $foreground
        iconic = ($alive -and $script:Native::IsIconic($Window)); visible = ($alive -and $script:Native::IsWindowVisible($Window)) }
    if ($Window -ne [IntPtr]::Zero) {
        $record.browserWindow = $Window.ToInt64()
        $record.browserWindowAlive = $alive
        if ($null -ne $script:Context.Geometry) { $record.geometry = & $script:Context.Geometry $Window }
    }
    foreach ($key in $Extra.Keys) { $record[$key] = $Extra[$key] }
    Add-Jsonl -Record $record
    if ($PassThru) { return $record }
}

function Set-ChecksPSModulePath {
    # Started from PowerShell 7, Windows PowerShell inherits a PSModulePath without its own modules (NetTCPIP,
    # Microsoft.PowerShell.Utility); a check that calls Get-NetTCPConnection or Get-FileHash then fails without a
    # regression in the product (DW-182). The Machine and User values are the ones a console started from Explorer has.
    $env:PSModulePath = (@([Environment]::GetEnvironmentVariable('PSModulePath', 'Machine'), [Environment]::GetEnvironmentVariable('PSModulePath', 'User')) | Where-Object { $_ }) -join ';'
}

function Test-LockOwnerAlive {
    # A process started after the lock was written only reuses the pid.
    # StartTime throws or is empty for a protected or other-user process (DW-138); then Win32_Process.CreationDate,
    # which CIM gives for every process. When no source gives a start time the pid counts as held, as AGENTS.md says
    # (an unknown start time is not a proof of reuse; DW-202: 12.10 had turned it into "free").
    # -StartSource is the self-test's seam: a script block that gets the pid and returns the start time (or $null)
    # in place of both sources; the process itself is still looked up.
    param([int]$OwnerPid, [object]$StartedAt, [scriptblock]$StartSource = $null)
    $process = Get-Process -Id $OwnerPid -ErrorAction SilentlyContinue
    if ($null -eq $process) { return $false }
    $start = $null
    if ($null -ne $StartSource) {
        try { $start = & $StartSource $OwnerPid } catch { $start = $null }
    }
    else {
        try { $start = $process.StartTime } catch { $start = $null }
        if ($null -eq $start) {
            try { $start = (Get-CimInstance -ClassName Win32_Process -Filter "ProcessId = $OwnerPid" -ErrorAction Stop).CreationDate }
            catch { $start = $null }
        }
    }
    if ($null -eq $start) { return $true }
    # A startedAt that is missing ($null does not convert to DateTimeOffset, it throws) or does not parse reaches the catch: it
    # cannot show reuse, so a live pid holds the lock, as before 12.10.
    try { return ([DateTimeOffset]$start) -le ([DateTimeOffset]$StartedAt) }
    catch { return $true }
}

function Read-LockRecord {
    param([string]$Path)
    try { return (Get-Content -LiteralPath $Path -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop) }
    catch { return $null }
}

function Get-ForegroundLockEnvOwner {
    # The pid in MS_FOREGROUND_LOCK_OWNER (6.12, AD-21), or 0. The live-run script sets it for the checks it runs, so a lock
    # that names the script is its own. Only a positive int32 without spaces counts; any other value is as good as none.
    # The same rule is in lockOwnerEnv of tools/netflix-probe-common.mjs (one table, tools/fixtures/foreground-lock-cases.json).
    # \A and \z, not ^ and $: in .NET, $ also matches before a final newline.
    $value = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    if ($null -eq $value -or $value -notmatch '\A[1-9][0-9]{0,9}\z') { return 0 }
    if ([long]$value -gt 2147483647) { return 0 }
    return [int]$value
}

function Set-ForegroundLockEnvOwner {
    # Sets MS_FOREGROUND_LOCK_OWNER of this process, or removes it for $null. The removal goes through [NullString]: a plain $null for a string parameter of a .NET method
    # becomes '' in PowerShell 7, and the variable would stay in the environment of every child process as an empty value.
    param([AllowNull()][object]$Value)
    if ($null -eq $Value) { [Environment]::SetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER', [NullString]::Value) }
    else { [Environment]::SetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER', [string]$Value) }
}
function Get-ForegroundLockState {
    # free, own, dead or held. A file without JSON is a writer between CreateNew and the write, unless it is old.
    # own: the lock names this process (-OwnerPid) or the live-run script (MS_FOREGROUND_LOCK_OWNER, also with -OwnerPid 0).
    # An unreadable file stays unreadable also with the variable: the variable frees only a lock whose pid it names.
    param([string]$Path, [int]$OwnerPid)
    if (-not (Test-Path -LiteralPath $Path)) { return 'free' }
    $record = Read-LockRecord -Path $Path
    if ($null -eq $record -or $null -eq $record.pid) {
        try { $age = [DateTime]::UtcNow - (Get-Item -LiteralPath $Path -ErrorAction Stop).LastWriteTimeUtc }
        catch { return 'free' }
        if ($age.TotalSeconds -gt 5) { return 'dead' }
        return 'held'
    }
    if ([int]$record.pid -eq $OwnerPid) { return 'own' }
    $envOwner = Get-ForegroundLockEnvOwner
    if ($envOwner -ne 0 -and [int]$record.pid -eq $envOwner) { return 'own' }
    if (Test-LockOwnerAlive -OwnerPid ([int]$record.pid) -StartedAt $record.startedAt) { return 'held' }
    return 'dead'
}

function Wait-ForegroundLock {
    # '' once foreground.lock of the live run is free (AGENTS.md, AD-21): gone, this process's, the live-run script's (MS_FOREGROUND_LOCK_OWNER), naming a dead pid, naming
    # a pid that started after the lock (reuse), or an unreadable file older than 5 s. While a live process holds it: a note
    # once, a look every 15 s, and the reason at the deadline. The caller turns the reason into its could-not-run.
    param([string]$LockPath = '', [int]$LockWaitMinutes = -1)
    if ($LockPath.Length -eq 0) { $LockPath = [string]$script:Context.LockPath }
    if ($LockWaitMinutes -lt 0) { $LockWaitMinutes = [int]$script:Context.LockWaitMinutes }
    $deadline = [DateTimeOffset]::UtcNow.AddMinutes($LockWaitMinutes)
    $announced = $false
    while ($true) {
        $state = Get-ForegroundLockState -Path $LockPath -OwnerPid $PID
        if ($state -eq 'free' -or $state -eq 'own') { return '' }
        if ($state -eq 'dead') {
            $record = Read-LockRecord -Path $LockPath
            if ($null -eq $record -or $null -eq $record.pid) { Note 'foreground.lock is an unreadable file older than 5 s' }
            elseif ($null -eq (Get-Process -Id ([int]$record.pid) -ErrorAction SilentlyContinue)) { Note ('foreground.lock names the dead pid {0}' -f $record.pid) }
            else { Note ('foreground.lock names the dead pid {0}: that process started after the lock, so it is not the live run' -f $record.pid) }
            return ''
        }
        if (-not $announced) { Note 'foreground.lock is held by the live run; waiting'; $announced = $true }
        if ([DateTimeOffset]::UtcNow -ge $deadline) { return "foreground.lock still held after $LockWaitMinutes minutes" }
        Start-Sleep -Seconds 15
    }
}

# --- The idle check of the live run (ticket 6.10, AD-21 "Idle check" and "Machine config") ---
# The live-run script (entry 11) runs before each item and between items only when nobody uses the machine. Get-IdleVerdict is the one decision: a pure function of facts
# and of the machine config. It reads no Win32 value, process, file, clock or environment variable: Get-IdleFacts reads the facts and Read-IdleMachineConfig reads the section
# of the machine from tools/live-run.config.json. The machine is idle only when all six signals are idle (input, notification, xinput, display-required, process, lock). A fact that is
# missing or has a value outside its table makes its signal busy with the suffix `:unreadable`.

function Read-IdleMachineConfig {
    # The section of one machine in the key `machines` of tools/live-run.config.json (the name of the section is COMPUTERNAME, compared without case), or $null when the file has no section for it.
    # Throws `Read-IdleMachineConfig: ...` for a schemaVersion other than 1 and for a found section that breaks a rule. A bad value is an error for the person who edits the file, never a silent default.
    # `process` = `busy` (UM760, where MediaStation starts with the machine) makes the machine never idle: the verdict is busy with `process:config`, and `processes` and `streamHost` are not read for it.
    param([string]$Path = '', [string]$ComputerName = '')
    if ($Path.Length -eq 0) { $Path = Join-Path $PSScriptRoot 'live-run.config.json' }
    if ($ComputerName.Length -eq 0) { $ComputerName = [string]$env:COMPUTERNAME }
    try { $json = Get-Content -LiteralPath $Path -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop }
    catch { throw "Read-IdleMachineConfig: cannot read '$Path': $($_.Exception.Message)" }
    if ($null -eq $json -or $null -eq $json.PSObject.Properties['schemaVersion'] -or ($json.schemaVersion -isnot [int] -and $json.schemaVersion -isnot [long]) -or $json.schemaVersion -ne 1) {
        throw "Read-IdleMachineConfig: '$Path' has no schemaVersion 1"
    }
    $machines = if ($null -ne $json.PSObject.Properties['machines']) { $json.machines } else { $null }
    if ($null -eq $machines) { return $null }
    $section = $null
    $sectionName = ''
    foreach ($property in $machines.PSObject.Properties) {
        if ($property.Name -ieq $ComputerName) { $section = $property.Value; $sectionName = $property.Name; break }
    }
    if ($null -eq $section) { return $null }
    $where = "machine '$sectionName' of '$Path'"
    $minutes = if ($null -ne $section.PSObject.Properties['inputIdleMinutes']) { $section.inputIdleMinutes } else { $null }
    if ($minutes -isnot [int] -and $minutes -isnot [long]) { throw "Read-IdleMachineConfig: $where needs inputIdleMinutes as a whole number above 0" }
    # The upper bound keeps minutes * 60 inside an int.
    if ($minutes -le 0 -or $minutes -gt 35000000) { throw "Read-IdleMachineConfig: $where needs inputIdleMinutes as a whole number from 1 to 35000000, not $minutes" }
    $process = if ($null -ne $section.PSObject.Properties['process']) { $section.process } else { $null }
    if ($process -isnot [string] -or ($process -cne 'list' -and $process -cne 'busy')) { throw "Read-IdleMachineConfig: $where needs process 'list' or 'busy', not '$process'" }
    $names = New-Object System.Collections.Generic.List[string]
    $listed = if ($null -ne $section.PSObject.Properties['processes']) { $section.processes } else { $null }
    if ($null -ne $listed) {
        foreach ($name in @($listed)) {
            if ($name -isnot [string] -or $name.Length -eq 0 -or $name -match '[*?\[\]]|\.exe\z') { throw "Read-IdleMachineConfig: $where needs processes as process names as Get-Process shows them (no .exe, no wildcard)" }
            $names.Add($name)
        }
    }
    $streamHost = $null
    $hostSection = if ($null -ne $section.PSObject.Properties['streamHost']) { $section.streamHost } else { $null }
    if ($null -ne $hostSection) {
        $hostProcess = if ($null -ne $hostSection.PSObject.Properties['process']) { $hostSection.process } else { $null }
        if ($hostProcess -isnot [string] -or $hostProcess.Length -eq 0 -or $hostProcess -match '[*?\[\]]|\.exe\z') { throw "Read-IdleMachineConfig: $where needs streamHost.process as a process name as Get-Process shows it (no .exe, no wildcard)" }
        $session = if ($null -ne $hostSection.PSObject.Properties['session']) { $hostSection.session } else { $null }
        if ($session -isnot [string] -or $session -cne 'udp-bound') { throw "Read-IdleMachineConfig: $where needs streamHost.session 'udp-bound', not '$session'" }
        $ports = New-Object System.Collections.Generic.List[int]
        $listedPorts = if ($null -ne $hostSection.PSObject.Properties['udpPorts']) { $hostSection.udpPorts } else { $null }
        foreach ($port in @($listedPorts)) {
            if (($port -isnot [int] -and $port -isnot [long]) -or $port -lt 1 -or $port -gt 65535) { throw "Read-IdleMachineConfig: $where needs streamHost.udpPorts as port numbers" }
            $ports.Add($port)
        }
        if ($ports.Count -eq 0) { throw "Read-IdleMachineConfig: $where needs at least one port in streamHost.udpPorts" }
        $streamHost = [pscustomobject]@{ Process = $hostProcess; Session = $session; UdpPorts = [int[]]$ports.ToArray() }
    }
    return [pscustomobject]@{ InputIdleMinutes = [int]$minutes; Process = $process; Processes = [string[]]$names.ToArray(); StreamHost = $streamHost }
}

function Get-IdleFacts {
    # The facts of Get-IdleVerdict, read from the machine; it writes nothing. Each read is its own try: a failed read gives $null for its field and never an exception.
    # InputIdleS (int, seconds), InputReadAt (DateTimeOffset UTC of the InputIdleS read, $null with it), NotificationState (int), XInput (4 lists of dwPacketNumber, one sample per -XInputIntervalMs over -XInputWindowS; -1 = no pad; a slot that fails is $null; $null when
    # xinput1_4.dll is missing), DisplayRequired (bool), Processes (string[] of the running process names), StreamSession (bool, $null without a streamHost in -Config) and LockState (free, own, dead, held).
    param([object]$Config = $null, [string]$LockPath = '', [int]$XInputWindowS = 60, [int]$XInputIntervalMs = 1000)
    if ($LockPath.Length -eq 0) { $LockPath = [string]$script:Context.LockPath }
    if ($XInputIntervalMs -lt 1) { $XInputIntervalMs = 1000 }
    $idleType = [MediaStationChecks.IdleNative]
    $xinput = $null
    try {
        $samples = [Math]::Max(2, [int][Math]::Floor($XInputWindowS * 1000 / $XInputIntervalMs) + 1)
        $slots = @($null, $null, $null, $null)
        $lists = @(
            (New-Object 'System.Collections.Generic.List[object]'), (New-Object 'System.Collections.Generic.List[object]'),
            (New-Object 'System.Collections.Generic.List[object]'), (New-Object 'System.Collections.Generic.List[object]')
        )
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        for ($sample = 0; $sample -lt $samples; $sample++) {
            for ($slot = 0; $slot -lt 4; $slot++) {
                $packet = $idleType::XInputPacket($slot)
                if ($packet -eq -2) { $lists[$slot].Add($null) } else { $lists[$slot].Add([long]$packet) }
            }
            if ($sample -lt $samples - 1) {
                $wait = ($sample + 1) * $XInputIntervalMs - $clock.ElapsedMilliseconds
                if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }
            }
        }
        for ($slot = 0; $slot -lt 4; $slot++) {
            # A slot with one failed sample is not readable: one $null makes the whole slot $null.
            $slots[$slot] = if ($lists[$slot].Contains($null)) { $null } else { , @($lists[$slot].ToArray()) }
        }
        $xinput = $slots
    }
    catch { $xinput = $null }
    # Read after the pad window: a key pressed during the window is then in InputIdleS.
    # InputReadAt is the moment of that read (UTC). Between items the caller gives -InputThresholdS = InputReadAt - the end of the item before, in whole seconds rounded down: then input after the end of the item is busy, and the item's own input is not.
    $inputIdleS = $null
    $inputReadAt = $null
    try { $ms = $idleType::InputIdleMs(); $inputReadAt = [DateTimeOffset]::UtcNow; if ($ms -ge 0) { $inputIdleS = [int][Math]::Floor($ms / 1000) } else { $inputReadAt = $null } } catch { $inputIdleS = $null; $inputReadAt = $null }
    $notification = $null
    try { $state = $idleType::NotificationState(); if ($state -ge 0) { $notification = [int]$state } } catch { $notification = $null }
    $displayRequired = $null
    try { $flag = $idleType::DisplayRequired(); if ($flag -ge 0) { $displayRequired = ($flag -eq 1) } } catch { $displayRequired = $null }
    # One snapshot gives both the names and the pids of the stream host, so the verdict never sees the host in Processes while the session read found no host pid.
    $processes = $null
    $snapshot = $null
    try { $snapshot = @(Get-Process -ErrorAction Stop); $processes = [string[]]@($snapshot | ForEach-Object { $_.ProcessName } | Sort-Object -Unique) } catch { $processes = $null; $snapshot = $null }
    $streamSession = $null
    if ($null -ne $Config -and $null -ne $Config.StreamHost -and $null -ne $snapshot) {
        try {
            $hostName = [string]$Config.StreamHost.Process
            $hostPids = @($snapshot | Where-Object { $_.ProcessName -ieq $hostName } | ForEach-Object { $_.Id })
            if ($hostPids.Count -eq 0) { $streamSession = $false }
            else {
                # One call per pid: with several pids, one that owns no endpoint makes the whole call fail with `CmdletizationQuery_NotFound`, and the endpoints of the others are lost.
                # That error for one pid is an answer (this process has no UDP endpoint: the host waits for a client). Any other error is not, also a missing cmdlet (CommandNotFoundException has the category ObjectNotFound too).
                $endpoints = @()
                foreach ($hostPid in $hostPids) {
                    try { $endpoints += @(Get-NetUDPEndpoint -OwningProcess $hostPid -ErrorAction Stop) }
                    catch { if ($_.FullyQualifiedErrorId -notmatch '^CmdletizationQuery_NotFound') { throw } }
                }
                $ports = @($Config.StreamHost.UdpPorts)
                $streamSession = (@($endpoints | Where-Object { $ports -contains [int]$_.LocalPort }).Count -gt 0)
            }
        }
        catch { $streamSession = $null }
    }
    $lockState = $null
    try { $lockState = Get-ForegroundLockState -Path $LockPath -OwnerPid $PID } catch { $lockState = $null }
    return [pscustomobject]@{
        InputIdleS = $inputIdleS
        InputReadAt = $inputReadAt
        NotificationState = $notification
        XInput = $xinput
        DisplayRequired = $displayRequired
        Processes = $processes
        StreamSession = $streamSession
        LockState = $lockState
    }
}

function Get-IdleVerdict {
    # Pure (ticket 6.10, AD-21): the decision on the facts of Get-IdleFacts (-Facts, a hashtable or an object) and on the section of the machine (-Config of Read-IdleMachineConfig).
    # `idle` is $true only when each of the six signals is idle. `reasons` lists the busy signals in a fixed order (input, notification, xinput, display-required, process, lock) as the signal
    # name, with the suffix `:unreadable` for a fact that is missing or outside its table, `:config` for a machine whose config says `process = busy`, and `:locked` for a locked screen.
    # A locked screen (NotificationState 1) makes `result` could-not-run with `reason` locked, also when other signals are busy: it names the cause that the person must remove. Otherwise `result`
    # is idle or busy, and `reason` is '' or busy. -InputThresholdS replaces the threshold of the config (the run uses it between items: InputReadAt of the facts minus the end of the item before, see Get-IdleFacts).
    # -BetweenItems leaves out the lock signal: the lock of the run is its own then. A missing -Config is busy with the reason `config`.
    param([object]$Facts, [object]$Config, [int]$InputThresholdS = 0, [switch]$BetweenItems)
    $fact = {
        param([string]$Name)
        if ($null -eq $Facts) { return $null }
        # The comma keeps a list of one item a list: a plain return would unroll it into the item.
        if ($Facts -is [System.Collections.IDictionary]) { if ($Facts.Contains($Name)) { return ,$Facts[$Name] } else { return $null } }
        $property = $Facts.PSObject.Properties[$Name]
        if ($null -eq $property) { return $null }
        return ,$property.Value
    }
    $isWhole = { param($Value) $null -ne $Value -and $Value -isnot [bool] -and ($Value -is [int] -or $Value -is [long] -or $Value -is [uint32] -or $Value -is [int16] -or $Value -is [byte]) }
    $inputIdleS = & $fact 'InputIdleS'
    $notification = & $fact 'NotificationState'
    $xinputFact = & $fact 'XInput'
    $displayRequired = & $fact 'DisplayRequired'
    $processesFact = & $fact 'Processes'
    $streamSession = & $fact 'StreamSession'
    $lockState = & $fact 'LockState'
    $reasons = New-Object System.Collections.Generic.List[string]
    $locked = $false
    $xinputTexts = $null
    $matched = $null

    if ($null -eq $Config) {
        $reasons.Add('config')
    }
    else {
        # input
        # A config that did not come from Read-IdleMachineConfig can hold anything: a value that is not a whole number gives the threshold 0 (input:unreadable), never an exception.
        $configMinutes = $Config.InputIdleMinutes
        $threshold = if ($PSBoundParameters.ContainsKey('InputThresholdS')) { $InputThresholdS } elseif ((& $isWhole $configMinutes) -and $configMinutes -gt 0 -and $configMinutes -le 35000000) { [int]$configMinutes * 60 } else { 0 }
        if (-not (& $isWhole $inputIdleS) -or $inputIdleS -lt 0 -or $threshold -le 0) { $reasons.Add('input:unreadable') }
        elseif ($inputIdleS -lt $threshold) { $reasons.Add('input') }
    }

    # notification: 5 (accepts notifications) and 6 (quiet time) are idle; 2, 3, 4 and 7 are a person at work; 1 is a locked screen.
    if (-not (& $isWhole $notification)) { $reasons.Add('notification:unreadable') }
    elseif ($notification -eq 1) { $locked = $true; $reasons.Add('notification:locked') }
    elseif ($notification -eq 2 -or $notification -eq 3 -or $notification -eq 4 -or $notification -eq 7) { $reasons.Add('notification') }
    elseif ($notification -ne 5 -and $notification -ne 6) { $reasons.Add('notification:unreadable') }

    # xinput: 4 slots, each a list of dwPacketNumber (-1 = no pad). One number all through the window is idle (a pad that sits still, or no pad); a change, or a pad that came in the window, is busy.
    $xinputReadable = $false
    if ($xinputFact -is [System.Collections.IList] -and $xinputFact.Count -eq 4) {
        $xinputReadable = $true
        $xinputTexts = New-Object System.Collections.Generic.List[string]
        for ($slot = 0; $slot -lt 4; $slot++) {
            $list = $xinputFact[$slot]
            $numbers = New-Object System.Collections.Generic.List[long]
            $slotOk = $null -ne $list -and $list -isnot [string]
            if ($slotOk) {
                foreach ($number in @($list)) {
                    if (-not (& $isWhole $number)) { $slotOk = $false; break }
                    $numbers.Add([long]$number)
                }
                if ($numbers.Count -eq 0) { $slotOk = $false }
            }
            if (-not $slotOk) { $xinputTexts.Add('unreadable'); continue }
            $distinct = @($numbers | Sort-Object -Unique)
            if ($distinct.Count -gt 1) { $xinputTexts.Add('changed') }
            elseif ($distinct[0] -eq -1) { $xinputTexts.Add('none') }
            else { $xinputTexts.Add('idle') }
        }
    }
    if (-not $xinputReadable) { $reasons.Add('xinput:unreadable') }
    elseif ($xinputTexts.Contains('unreadable')) { $reasons.Add('xinput:unreadable') }
    elseif ($xinputTexts.Contains('changed')) { $reasons.Add('xinput') }

    # display-required: a game, a player or a stream holds the display awake.
    if ($displayRequired -isnot [bool]) { $reasons.Add('display-required:unreadable') }
    elseif ($displayRequired) { $reasons.Add('display-required') }

    # process: the names of the config (compared without case), and a stream host with a session.
    if ($null -ne $Config) {
        # A `process` value outside the table ('list', 'busy'), or `processes` that is not a list of names, is busy: the verdict does not trust a config that skipped Read-IdleMachineConfig.
        $configNames = $Config.Processes
        $configNamesOk = $null -eq $configNames -or ($configNames -is [System.Collections.IEnumerable] -and $configNames -isnot [string] -and @($configNames | Where-Object { $_ -isnot [string] -or $_.Length -eq 0 }).Count -eq 0)
        if ($Config.Process -ceq 'busy') { $reasons.Add('process:config') }
        elseif ($Config.Process -cne 'list' -or -not $configNamesOk) { $reasons.Add('process:unreadable') }
        elseif ($processesFact -isnot [System.Collections.IEnumerable] -or $processesFact -is [string]) { $reasons.Add('process:unreadable') }
        else {
            $running = @($processesFact | ForEach-Object { [string]$_ })
            $found = New-Object System.Collections.Generic.List[string]
            foreach ($name in @($Config.Processes)) {
                if ($running -contains $name) { $found.Add([string]$name) }
            }
            $hostRunning = $false
            if ($null -ne $Config.StreamHost) {
                $hostName = [string]$Config.StreamHost.Process
                $hostRunning = ($running -contains $hostName)
            }
            if ($hostRunning -and $streamSession -is [bool] -and $streamSession -and -not $found.Contains($hostName)) { $found.Add($hostName) }
            if ($found.Count -gt 0) { $reasons.Add('process'); $matched = [string[]]$found.ToArray() }
            elseif ($hostRunning -and $streamSession -isnot [bool]) { $reasons.Add('process:unreadable') }
        }
    }

    # lock: foreground.lock of the pause measurement. Only free and dead are idle; own is busy before a run. Between items the lock is the run's own, so the signal is left out.
    if (-not $BetweenItems) {
        if ($lockState -isnot [string] -or ($lockState -cne 'free' -and $lockState -cne 'dead' -and $lockState -cne 'own' -and $lockState -cne 'held')) { $reasons.Add('lock:unreadable') }
        elseif ($lockState -ceq 'own' -or $lockState -ceq 'held') { $reasons.Add('lock') }
    }

    # `reasons` is in the fixed order of the checks above (config, input, notification, xinput, display-required, process, lock).
    $result = 'idle'
    $reason = ''
    if ($locked) { $result = 'could-not-run'; $reason = 'locked' }
    elseif ($reasons.Count -gt 0) { $result = 'busy'; $reason = 'busy' }
    return [pscustomobject]@{
        idle = ($reasons.Count -eq 0)
        result = $result
        reason = $reason
        reasons = [string[]]$reasons.ToArray()
        inputIdleS = $inputIdleS
        notificationState = $notification
        xinput = if ($null -ne $xinputTexts) { [string[]]$xinputTexts.ToArray() } else { $null }
        displayRequired = $displayRequired
        processes = $matched
    }
}

function Get-OskReplayText {
    # The text a reader of the app log gets by walking a fresh on-screen keyboard through <Steps> (ticket 8.13, retro F25): a port of
    # OskPanelModel.Apply of the app (src/MediaStation.App/Shell/OskPanelModel.cs), a pure function with no log or window. The panel starts on the
    # letters layer with the focus on q, so a sequence of (kind, phase) is enough to replay it. A step is an object or hashtable with `kind`
    # (up, down, left, right, ok, back) and `phase` (press, repeat, long), as the lowercase names of the log. Delete removes the last character,
    # Spacja types ' ', "Gotowe" and Back type nothing. The check uses it to prove that the log no longer carries such a sequence.
    param([object[]]$Steps = @())

    $width = { param([string]$Kind) switch ($Kind) { 'delete' { 200 } 'layer' { 200 } 'space' { 904 } 'done' { 260 } default { 128 } } }
    $gap = 12
    $variantsOf = @{
        'a' = @([string][char]0x0105)
        'c' = @([string][char]0x0107)
        'e' = @([string][char]0x0119)
        'l' = @([string][char]0x0142)
        'n' = @([string][char]0x0144)
        'o' = @([string][char]0x00F3)
        's' = @([string][char]0x015B)
        'z' = @([string][char]0x017A, [string][char]0x017C)
    }

    # One centered row: each key has the width of its kind and the keys are $gap apart (OskPanelModel.Place).
    $place = {
        param([string]$Layer, [int]$Row, [object[]]$Keys)
        $rowWidth = $gap * ($Keys.Count - 1)
        foreach ($key in $Keys) { $rowWidth += & $width $key.Kind }
        $left = -$rowWidth / 2
        $placed = New-Object System.Collections.Generic.List[object]
        for ($c = 0; $c -lt $Keys.Count; $c++) {
            $w = & $width $Keys[$c].Kind
            $placed.Add([pscustomobject]@{ Kind = $Keys[$c].Kind; Text = $Keys[$c].Text; Row = $Row; Col = $c; X = $left + ($w / 2); Layer = $Layer })
            $left += $w + $gap
        }
        return , $placed.ToArray()
    }
    $special = { param([string]$Kind) [pscustomobject]@{ Kind = $Kind; Text = $null } }
    $characters = { param([string]$Kind, [string]$Chars) foreach ($ch in $Chars.ToCharArray()) { [pscustomobject]@{ Kind = $Kind; Text = [string]$ch } } }

    $letters = New-Object System.Collections.Generic.List[object]
    $letters.Add((& $place 'letters' 0 @(& $characters 'letter' 'qwertyuiop')))
    $letters.Add((& $place 'letters' 1 @(& $characters 'letter' 'asdfghjkl')))
    $letters.Add((& $place 'letters' 2 @(@(& $characters 'letter' 'zxcvbnm') + @(& $special 'delete'))))
    $letters.Add((& $place 'letters' 3 @((& $special 'layer'), (& $special 'space'), (& $special 'done'))))
    $symbols = New-Object System.Collections.Generic.List[object]
    $symbols.Add((& $place 'symbols' 0 @(& $characters 'symbol' '1234567890')))
    $symbols.Add((& $place 'symbols' 1 @(& $characters 'symbol' '@._-')))
    $symbols.Add((& $place 'symbols' 2 @(, (& $special 'delete'))))
    $symbols.Add((& $place 'symbols' 3 @((& $special 'layer'), (& $special 'space'), (& $special 'done'))))
    $layers = @{ letters = $letters; symbols = $symbols }

    $text = New-Object System.Text.StringBuilder
    $state = @{ layer = 'letters'; focus = $letters[0][0]; anchor = $letters[0][0].X; variants = @(); source = $null }
    $type = { param([string]$Typed) if ($null -ne $Typed) { [void]$text.Append($Typed) } }
    $closeVariants = {
        param([string]$Typed)
        $state.focus = $state.source
        $state.anchor = $state.focus.X
        $state.source = $null
        $state.variants = @()
        & $type $Typed
    }
    $move = {
        param([string]$Direction)
        if ($null -ne $state.source) {
            if ($Direction -ne 'left' -and $Direction -ne 'right') { return }
            $column = $state.focus.Col + $(if ($Direction -eq 'left') { -1 } else { 1 })
            if ($column -lt 0 -or $column -ge $state.variants.Count) { return }
            $state.focus = $state.variants[$column]
            return
        }
        $rows = $layers[$state.layer]
        if ($Direction -eq 'left' -or $Direction -eq 'right') {
            $row = $rows[$state.focus.Row]
            $column = $state.focus.Col + $(if ($Direction -eq 'left') { -1 } else { 1 })
            if ($column -lt 0 -or $column -ge $row.Count) { return }
            $state.focus = $row[$column]
            $state.anchor = $state.focus.X
            return
        }
        $next = $state.focus.Row + $(if ($Direction -eq 'up') { -1 } else { 1 })
        if ($next -lt 0 -or $next -ge $rows.Count) { return }
        # The key of the next row whose center is closest to where the focus came from horizontally; the first of equals. The anchor stays.
        $best = $null
        foreach ($key in $rows[$next]) {
            if ($null -eq $best -or [math]::Abs($key.X - $state.anchor) -lt [math]::Abs($best.X - $state.anchor)) { $best = $key }
        }
        $state.focus = $best
    }
    $press = {
        switch ($state.focus.Kind) {
            'done' { }
            'delete' { if ($text.Length -gt 0) { $text.Length = $text.Length - 1 } }
            'space' { & $type ' ' }
            'layer' {
                $state.layer = if ($state.layer -eq 'letters') { 'symbols' } else { 'letters' }
                $rows = $layers[$state.layer]
                $state.focus = $rows[$rows.Count - 1][0]
                $state.anchor = $state.focus.X
            }
            'variant' { & $closeVariants $state.focus.Text }
            default { & $type $state.focus.Text }
        }
    }
    $openVariants = {
        if ($null -ne $state.source -or $state.focus.Kind -ne 'letter' -or -not $variantsOf.ContainsKey($state.focus.Text)) { return }
        $state.source = $state.focus
        $list = New-Object System.Collections.Generic.List[object]
        $index = 0
        foreach ($variant in $variantsOf[$state.focus.Text]) {
            $list.Add([pscustomobject]@{ Kind = 'variant'; Text = $variant; Row = -1; Col = $index; X = $state.focus.X + ($index * (128 + $gap)); Layer = $state.layer })
            $index++
        }
        $state.variants = $list.ToArray()
        $state.focus = $state.variants[0]
    }

    foreach ($step in $Steps) {
        $kind = ([string]$step.kind).ToLowerInvariant()
        $phase = ([string]$step.phase).ToLowerInvariant()
        if ($kind -in @('up', 'down', 'left', 'right') -and $phase -in @('press', 'repeat')) { & $move $kind }
        elseif ($kind -eq 'ok' -and $phase -eq 'press') { & $press }
        elseif ($kind -eq 'ok' -and $phase -eq 'long') { & $openVariants }
        elseif ($kind -eq 'back' -and $phase -eq 'press' -and $null -ne $state.source) { & $closeVariants $null }
    }
    return $text.ToString()
}

function Get-OskShowLeaks {
    # What the app log of one run gives away of the text typed into the on-screen keyboard (ticket 8.13, retro F25; independent review): a pure function
    # over parsed log entries (Get-RunEntries), used by step 8 of tools/check-osk-netflix.ps1 and tested in tools/check-run-entries.ps1.
    # A show runs from its `oskOpened` to the `oskClosed` of the same showId; without one, up to the next `oskOpened` or the end of the log.
    # Inside a show it counts:
    #   panelActionEntries  `action` entries of a panel key (up, down, left, right, ok, back); Home and Keyboard stay;
    #   appliedWithKind     `oskActionApplied` entries with `kind` or `phase`;
    #   otherKeyEntries     any other entry with a panel `kind` (e.g. `shellActionDropped`) or a raw key code (`vk`, `usage`: the input trace);
    #   fieldsOutsideList   entries of the keyboard port with a field outside the list of its `msg` (the list of the xunit test
    #                       `Every_entry_of_the_port_in_a_whole_run_holds_only_the_fields_of_the_allowed_list`).
    # The structural counts are the gate. The replay (every (kind, phase) of a panel key in a show through Get-OskReplayText) is diagnostic only: its
    # input is the entries the counts already flag, so it adds the evidence that such a sequence would spell the marker. Only its length and whether
    # it holds -Marker are returned, never the text.
    param([object[]]$Entries = @(), [string]$Marker = '')

    $panelKeys = @('up', 'down', 'left', 'right', 'ok', 'back')
    $portFields = @{
        oskPanelShown     = @('showId', 'targetKind', 'appId', 'hwnd')
        oskActionApplied  = @('showId', 'focusChanged', 'typed', 'deleted', 'close')
        oskActionDropped  = @('showId', 'reason')
        oskPointerApplied = @('showId', 'event', 'focusChanged', 'typed', 'deleted', 'close')
        oskPanelHidden    = @('showId')
        oskFont           = @('requested', 'loaded', 'loadedBody', 'error')
        oskOpened         = @('showId', 'appId', 'reason', 'field')
        oskFieldGained    = @('showId', 'appId', 'reason')
    }
    $namesOf = {
        param($Data)
        if ($null -eq $Data) { return , @() }
        if ($Data -is [System.Collections.IDictionary]) { return , @($Data.Keys | ForEach-Object { [string]$_ }) }
        return , @($Data.PSObject.Properties | ForEach-Object { $_.Name })
    }
    $result = [ordered]@{ shows = 0; panelActionEntries = 0; appliedWithKind = 0; otherKeyEntries = 0; fieldsOutsideList = 0; replayLength = 0; replayHoldsMarker = $false }
    for ($i = 0; $i -lt $Entries.Count; $i++) {
        if ($Entries[$i].msg -ne 'oskOpened' -or $null -eq $Entries[$i].data -or $null -eq $Entries[$i].data.showId) { continue }
        $showId = [string]$Entries[$i].data.showId
        $end = $Entries.Count - 1
        for ($j = $i + 1; $j -lt $Entries.Count; $j++) {
            if ($Entries[$j].msg -eq 'oskClosed' -and $null -ne $Entries[$j].data -and [string]$Entries[$j].data.showId -eq $showId) { $end = $j; break }
            if ($Entries[$j].msg -eq 'oskOpened') { $end = $j - 1; break }
        }
        $result.shows++
        # One replay per msg: an `action` and an `oskActionApplied` of the same key are one step, not two.
        $stepsByMsg = @{}
        for ($k = $i + 1; $k -le $end; $k++) {
            $entry = $Entries[$k]
            $names = & $namesOf $entry.data
            $kind = if ($names -contains 'kind') { ([string]$entry.data.kind).ToLowerInvariant() } else { '' }
            $isPanelKind = $panelKeys -contains $kind
            if ($entry.msg -eq 'action') { if ($isPanelKind) { $result.panelActionEntries++ } }
            elseif ($entry.msg -eq 'oskActionApplied' -and ($names -contains 'kind' -or $names -contains 'phase')) { $result.appliedWithKind++ }
            elseif ($isPanelKind -or $names -contains 'vk' -or $names -contains 'usage') { $result.otherKeyEntries++ }
            if ($portFields.ContainsKey([string]$entry.msg)) {
                $allowed = $portFields[[string]$entry.msg]
                if (@($names | Where-Object { $allowed -notcontains $_ }).Count -gt 0) { $result.fieldsOutsideList++ }
            }
            if ($isPanelKind) {
                $msg = [string]$entry.msg
                if (-not $stepsByMsg.ContainsKey($msg)) { $stepsByMsg[$msg] = New-Object System.Collections.Generic.List[object] }
                $stepsByMsg[$msg].Add([pscustomobject]@{ kind = $kind; phase = [string]$entry.data.phase })
            }
        }
        foreach ($steps in $stepsByMsg.Values) {
            $text = Get-OskReplayText -Steps $steps.ToArray()
            $result.replayLength += $text.Length
            if ($Marker.Length -gt 0 -and $text.Contains($Marker)) { $result.replayHoldsMarker = $true }
        }
    }
    return [pscustomobject]$result
}

function Get-ShellAfterOskClose {
    # Ticket 8.21 (DW-285, independent review): what of one show's log says that its close took the app to the shell. A pure function over parsed log
    # entries (Get-RunEntries), used after every Back by tools/check-osk-netflix.ps1 (Assert-NoShellAfterBack) and tools/check-netflix-dpad
    # (Close-OskByBack), and tested in tools/check-run-entries.ps1.
    # The show is found by -ShowId, not by counting closes. The scan runs from the show's `oskOpened` (or, without one, from the entry after the
    # previous `oskClosed`) to the close, because OrchestratorLoop writes a step's `appStateChanged` before its `oskClosed`: a Back that also left the
    # app shows up before the close, not after it. After the close it runs for -WindowMs by the entries' `ts` (an entry without a readable `ts` counts),
    # and never past the next `oskOpened`. The result counts `windowCommand ShowShell` entries and `appStateChanged` foreground>background entries (of
    # -AppId when given) in that range; `found` is false when no `oskClosed` has that showId. `shellForeground` (ticket 11.17, DW-291) counts the
    # `foregroundChanged` entries with `owner=shell` in the same range: the shell took the foreground without a `ShowShell`.
    param([object[]]$Entries = @(), [Parameter(Mandatory)][string]$ShowId, [string]$AppId = '', [int]$WindowMs = 1500)

    $result = [ordered]@{ found = $false; showShell = 0; leftForeground = 0; shellForeground = 0 }
    $close = -1
    for ($i = 0; $i -lt $Entries.Count; $i++) {
        if ($Entries[$i].msg -ceq 'oskClosed' -and $null -ne $Entries[$i].data -and [string]$Entries[$i].data.showId -ceq $ShowId) { $close = $i; break }
    }
    if ($close -lt 0) { return [pscustomobject]$result }
    $result.found = $true

    $start = 0
    for ($i = $close - 1; $i -ge 0; $i--) {
        if ($Entries[$i].msg -ceq 'oskOpened') { $start = $i + 1; break }
        if ($Entries[$i].msg -ceq 'oskClosed') { $start = $i + 1; break }
    }
    $tsOf = {
        param($Entry)
        if ($Entry.ts -is [DateTime]) { return [DateTimeOffset]::new([DateTime]::SpecifyKind($Entry.ts, 'Utc')) }
        $parsed = [DateTimeOffset]::MinValue
        if ([DateTimeOffset]::TryParse([string]$Entry.ts, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AssumeUniversal, [ref]$parsed)) { return $parsed }
        return $null
    }
    $closedAt = & $tsOf $Entries[$close]
    $end = $Entries.Count
    for ($i = $close + 1; $i -lt $Entries.Count; $i++) {
        if ($Entries[$i].msg -ceq 'oskOpened') { $end = $i; break }
        $at = & $tsOf $Entries[$i]
        if ($null -ne $closedAt -and $null -ne $at -and ($at - $closedAt).TotalMilliseconds -gt $WindowMs) { $end = $i; break }
    }

    for ($i = $start; $i -lt $end; $i++) {
        $entry = $Entries[$i]
        if ($null -eq $entry.data) { continue }
        if ($entry.msg -ceq 'windowCommand' -and [string]$entry.data.type -ceq 'ShowShell') { $result.showShell++ }
        elseif ($entry.msg -ceq 'appStateChanged' -and ('{0}>{1}' -f $entry.data.from, $entry.data.to).ToLowerInvariant() -ceq 'foreground>background' -and ($AppId.Length -eq 0 -or [string]$entry.data.appId -ceq $AppId)) { $result.leftForeground++ }
        elseif ($entry.msg -ceq 'foregroundChanged' -and [string]$entry.data.owner -ceq 'shell') { $result.shellForeground++ }
    }
    return [pscustomobject]$result
}

function Get-ShellAfterBackBudgetMs {
    # Ticket 11.17 (DW-293): how long after a Back that closed the keyboard the checks wait before they say "the app did not go to the shell". The
    # longest road to `ShowShell` is a page that answers at the deadline (BackPolicy.PageAnswerTimeout, 500 ms), then the executor's retry with its
    # foreground settle (`foregroundSettleMs` of settings.json, 100-2000, default 300), then one pass of the reconcile loop (Win32WindowManagerPort
    # ReconcileIntervalMs, 500 ms), and 200 ms of slack. With the default settle that is 1500 ms, the window the checks used before. A value outside
    # 100-2000, or none (-1), counts as the default, as ConfigValidation does not accept it either. This is the longest road on an idle window manager thread,
    # not a hard bound: Win32WindowManagerPort says the reconcile can wait on its thread queue, or be deferred while a window command has no result (DW-341).
    param([int]$ForegroundSettleMs = -1)
    $settle = if ($ForegroundSettleMs -ge 100 -and $ForegroundSettleMs -le 2000) { $ForegroundSettleMs } else { 300 }
    return 500 + $settle + 500 + 200
}

function Read-ForegroundSettleMs {
    # Ticket 11.17 (DW-293): `foregroundSettleMs` of the settings.json in -ConfigDir, read only; -1 (the default for Get-ShellAfterBackBudgetMs) when the
    # file or the property is missing or unreadable, so a check never fails on its way to a wait budget.
    param([Parameter(Mandatory)][string]$ConfigDir)
    $path = Join-Path $ConfigDir 'settings.json'
    if (-not (Test-Path -LiteralPath $path)) { return -1 }
    try {
        $settings = Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($null -ne $settings.foregroundSettleMs) { return [int]$settings.foregroundSettleMs }
    }
    catch { Write-Verbose "settings.json is unreadable: $($_.Exception.Message)" }
    return -1
}

function Resolve-CursorLanding {
    # Rules on the attempts of one cursor measurement (ticket 8.19, DW-267). An attempt is @{ off; drift }: `off` is the distance in px of the
    # first read from the target (the edge), `drift` the largest move in px between two reads taken 80 ms apart with the check itself idle.
    # `ok`: an attempt at rest (drift 0) landed within the threshold. `mismatch`: at least two attempts at rest, none landed, and their `off` agree
    # (they differ by at most ThresholdPx), so the injected coordinates and GetCursorPos really disagree by a steady amount (the old problem). `moving`:
    # too few attempts at rest to tell, or attempts at rest that disagree with each other (ticket 11.17, DW-271): another input source (a gyroscope
    # in a hand, a mouse) moved the cursor between the reads, which is a problem of its own, not a verdict on the product.
    param(
        [Parameter(Mandatory)][object[]]$Attempts,
        [Parameter(Mandatory)][int]$ThresholdPx
    )
    $still = @($Attempts | Where-Object { [int]$_.drift -eq 0 })
    $landed = @($still | Where-Object { [int]$_.off -le $ThresholdPx })
    $stillSpread = 0
    if ($still.Count -ge 2) {
        $stillOffs = @($still | ForEach-Object { [int]$_.off }) | Measure-Object -Minimum -Maximum
        $stillSpread = [int]($stillOffs.Maximum - $stillOffs.Minimum)
    }
    $maxDrift = 0
    foreach ($attempt in $Attempts) { if ([int]$attempt.drift -gt $maxDrift) { $maxDrift = [int]$attempt.drift } }
    if ($landed.Count -gt 0) {
        $verdict = 'ok'
        $off = [int](($landed | ForEach-Object { [int]$_.off } | Measure-Object -Minimum).Minimum)
    }
    elseif ($still.Count -ge 2 -and $stillSpread -le $ThresholdPx) {
        $verdict = 'mismatch'
        $off = [int](($still | ForEach-Object { [int]$_.off } | Measure-Object -Minimum).Minimum)
    }
    else {
        $verdict = 'moving'
        $off = [int](($Attempts | ForEach-Object { [int]$_.off } | Measure-Object -Minimum).Minimum)
    }
    return [pscustomobject]@{ verdict = $verdict; off = $off; still = $still.Count; maxDrift = $maxDrift }
}

function Get-MaxClipInset {
    # The largest corner inset the app's cursor clip can have (ticket 8.22, AD-8 "Narozniki"): the radius of the panel, 22 of 1696 of its width, in px, rounded up.
    param([Parameter(Mandatory)][int]$PanelWidth)
    return [int][math]::Ceiling(22 * $PanelWidth / 1696)
}

function Test-ClipInsetOfWindow {
    # How a cursor clip (GetClipCursor) sits in the rectangle of the keyboard window (ticket 8.22, DW-288). The app clips the cursor to the window rectangle
    # drawn in by one corner inset on all four sides, so a check that asks whether the clip is "on the keyboard window" compares against that rectangle, not
    # against the window rectangle (DW-243, step 6c). Rectangles are objects with Left, Top, Right, Bottom in physical px, the right and bottom edges outside.
    # `insets`: left, top, right, bottom gap of the clip inside the window. `same`: all four are equal. `inset`: the left gap. `onWindow`: the gaps are equal,
    # between -MinInset and -MaxInset. -MinInset 0 (the default) also takes the window rectangle itself, the app's rule for a window without a measurable region,
    # which is what "the clip is still on the window with a foreign window on top" must tell from a released clip; -MinInset 1 asks for the clip drawn in, so a
    # clip that came back as the whole window rectangle (the clip before ticket 8.22) is not "on the window". A clip outside the window or wider than it has
    # a negative gap and is on the window for neither.
    param(
        [Parameter(Mandatory)]$Clip,
        [Parameter(Mandatory)]$Rect,
        [Parameter(Mandatory)][int]$MaxInset,
        [int]$MinInset = 0
    )
    $insets = @(([int]$Clip.Left - [int]$Rect.Left), ([int]$Clip.Top - [int]$Rect.Top), ([int]$Rect.Right - [int]$Clip.Right), ([int]$Rect.Bottom - [int]$Clip.Bottom))
    $inset = $insets[0]
    $same = (@($insets | Where-Object { $_ -ne $inset }).Count -eq 0)
    return [pscustomobject]@{ insets = $insets; inset = $inset; same = $same; onWindow = ($same -and $inset -ge $MinInset -and $inset -le $MaxInset) }
}

function Get-MoonlightClientPath {
    # The Moonlight client the product would start (ticket 10.3, AD-11): `moonlightExe` of settings.json when it is a non-empty string, otherwise the default
    # installation under %ProgramFiles%. A settings.json that is missing or unreadable means the default, so the checks resolve the client like MoonlightHost.
    # The file's existence is the caller's to test (Test-Path).
    param([Parameter(Mandatory)][string]$ConfigDir, [string]$ProgramFiles = $env:ProgramFiles)
    $settingsPath = Join-Path $ConfigDir 'settings.json'
    if (Test-Path -LiteralPath $settingsPath) {
        try {
            $settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
            $configured = $settings.moonlightExe
            if ($configured -is [string] -and -not [string]::IsNullOrWhiteSpace($configured)) { return $configured }
        }
        catch { Write-Verbose "settings.json is unreadable: $($_.Exception.Message)" }
    }
    return Join-Path $ProgramFiles 'Moonlight Game Streaming\Moonlight.exe'
}

function Get-NotepadProcessCount {
    # Notepad processes now (ticket 10.9, moved from check-native-tracer.ps1): a check that drives Notepad never starts while a person's one runs, because Notepad
    # of Windows 11 restores the tabs of the last session.
    return @(Get-Process -Name 'Notepad' -ErrorAction SilentlyContinue).Count
}

function Get-WindowTitleText {
    # The title of a window, '' when it has none or is gone.
    param([IntPtr]$Handle)
    $text = New-Object System.Text.StringBuilder 512
    [void]$script:Native::GetWindowTextW($Handle, $text, 512)
    return $text.ToString()
}

function Test-PopupHostClass {
    # A packaged (WinUI) app such as Notepad owns many top-level popup hosts of this class. Right after a key one of them can take the foreground for a moment,
    # before the window the key opens (11.7, E2E attempt 1: Ctrl+Shift+S, then the real "Save as" dialog of class #32770 came 0.7 s later), so a check that
    # looks for "another window of the app on top" must not take it for that window, and must not close it instead of the dialog.
    param([string]$ClassName)
    return $ClassName -like 'Microsoft.UI.Content.PopupWindowSiteBridge*'
}

function Wait-WindowTitle {
    # The title of a window once it contains -Contains (case-insensitive), polled for up to -Seconds; the last title read
    # otherwise ('' for no window), so the caller can name it in its failure. A packaged Notepad shows a bare 'Notepad'
    # for a moment after its window exists, before the file name is in the title (10.9, E2E attempt 2, F1).
    # -TitleReader (a scriptblock taking the handle) replaces the window read in the self-test.
    param([IntPtr]$Handle, [string]$Contains, [double]$Seconds = 5, [scriptblock]$TitleReader = $null)
    $script:lastWaitedTitle = ''
    [void](Wait-For -Seconds $Seconds -Condition {
        $script:lastWaitedTitle = if ($null -ne $TitleReader) { [string](& $TitleReader $Handle) } else { Get-WindowTitleText -Handle $Handle }
        $script:lastWaitedTitle.IndexOf($Contains, [StringComparison]::OrdinalIgnoreCase) -ge 0
    })
    return $script:lastWaitedTitle
}

function Get-ManagedShellHandle {
    # The window of the shell of a running MediaStation: the `managedShell` entry of its log (the handle the WindowManager manages), else its main window.
    param($App)
    $shell = [IntPtr]$App.MainWindowHandle
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -ne $managed) { $shell = [IntPtr]([int64]$managed.data.hwnd) }
    return $shell
}

function Send-ShellTileKey {
    # A key on the shell: brings the shell window to the front first, then presses it (-HoldMs > 60 for a long press).
    param($App, [byte]$Vk, [string]$Name, [int]$HoldMs = 60, [switch]$NoLeadIn)
    # -NoLeadIn: no 2 s pause first (a check that must land the key in a window of a fraction of a second after the shell is up).
    if (-not $NoLeadIn) { Start-Sleep -Seconds 2 }
    Set-Front -Handle (Get-ManagedShellHandle -App $App)
    Start-Sleep -Milliseconds 800
    Note "injected $Name"
    Send-Key -Vk $Vk -HoldMs $HoldMs
}

function Send-AppMenuKey {
    # A key inside the open AppMenu: the shell is the foreground window, so no Set-Front (its Alt tap) between menu keys.
    param([byte]$Vk, [string]$Name)
    Start-Sleep -Milliseconds 700
    Note "injected $Name"
    Send-Key -Vk $Vk
}

function Get-RunEntriesSince {
    # The entries of the run (-Msg: only that message) after the first -Mark entries; -Mark is the count of Get-RunEntries at the start of a phase.
    param([int]$ProcessId, [int]$Mark, [string]$Msg = '')
    $all = @(Get-RunEntries -ProcessId $ProcessId)
    $out = @()
    for ($i = $Mark; $i -lt $all.Count; $i++) {
        if ($Msg.Length -eq 0 -or $all[$i].msg -eq $Msg) { $out += $all[$i] }
    }
    return $out
}

function Test-FailedStateEntry {
    # True for the one warn entry that entering Failed leaves in the log (ticket 11.4, DW-175, AD-14 "Wejscie w Failed"):
    # appStateChanged on warn with data.to 'failed'. The one place of the rule "allowed only with to: failed, never by the name
    # alone": a check that lists its allowed warn entries lets this one through with this function, not with the name.
    param([object]$Entry)
    if ($null -eq $Entry) { return $false }
    if ($null -eq $Entry.msg -or $null -eq $Entry.level) { return $false }
    if (-not ([string]$Entry.msg -ceq 'appStateChanged' -and [string]$Entry.level -ceq 'warn')) { return $false }
    $data = $Entry.data
    if ($null -eq $data -or $null -eq $data.to) { return $false }
    return ([string]$data.to -ceq 'failed')
}

# --- Install and supervise checks (tickets 11.1, 11.2): shared by tools/check-install.ps1 and tools/check-supervise.ps1 ---

function ConvertTo-UtcOffset {
    param([object]$Value)
    if ($Value -is [DateTime]) { return ([DateTimeOffset]$Value).ToUniversalTime() }
    return [DateTimeOffset]::Parse([string]$Value, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::AssumeUniversal).ToUniversalTime()
}

function ConvertTo-Entries {
    param([string[]]$Lines)
    return @($Lines | Where-Object { $_.Trim().Length -gt 0 } | ForEach-Object { $_ | ConvertFrom-Json })
}

function Test-PathUnderFolder {
    # Case-insensitive prefix test on a folder boundary; a path that cannot be read is under nothing.
    param([string]$Path, [string]$Folder)
    if ([string]::IsNullOrEmpty($Path) -or [string]::IsNullOrEmpty($Folder)) { return $false }
    return $Path.StartsWith($Folder.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)
}

function Get-PreflightReason {
    # '' when it is safe to run: the mutex is free and every MediaStation.exe runs from under $TempRoot (an earlier run of the check).
    param([bool]$MutexExists, [object[]]$Processes, [string]$TempRoot)
    if ($MutexExists) { return 'the instance mutex Local\MediaStation.SingleInstance is held: another MediaStation instance runs' }
    foreach ($process in @($Processes)) {
        if (Test-PathUnderFolder -Path $process.ExecutablePath -Folder $TempRoot) { continue }
        if ([string]::IsNullOrEmpty($process.ExecutablePath)) { return "a MediaStation.exe runs and its path cannot be read (pid $($process.ProcessId))" }
        return "MediaStation.exe already runs (pid $($process.ProcessId), $($process.ExecutablePath))"
    }
    return ''
}

function Get-FolderHash {
    # One hash over the relative names and the bytes of every file under a folder; 'absent' when there is no folder or no file in it
    # (install.ps1 may create an empty config\ on a machine that had none, and that is not a change of the user's files).
    param([string]$Folder)
    if (-not (Test-Path -LiteralPath $Folder -PathType Container)) { return 'absent' }
    if (@(Get-ChildItem -LiteralPath $Folder -Recurse -File).Count -eq 0) { return 'absent' }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $prefix = (Resolve-Path -LiteralPath $Folder).ProviderPath.TrimEnd('\') + '\'
        foreach ($file in @(Get-ChildItem -LiteralPath $Folder -Recurse -File | Sort-Object FullName)) {
            $nameBytes = $script:Utf8.GetBytes($file.FullName.Substring($prefix.Length).ToLowerInvariant() + "`n")
            [void]$sha.TransformBlock($nameBytes, 0, $nameBytes.Length, $null, 0)
            $bytes = [System.IO.File]::ReadAllBytes($file.FullName)
            [void]$sha.TransformBlock($bytes, 0, $bytes.Length, $null, 0)
        }
        [void]$sha.TransformFinalBlock([byte[]]@(), 0, 0)
        return ([System.BitConverter]::ToString($sha.Hash)).Replace('-', '')
    }
    finally { $sha.Dispose() }
}

function Invoke-ToolScript {
    # Runs another tools script in a new process of the same edition; returns its exit code and its output lines.
    param([string]$Script, [string[]]$ScriptArgs)
    $psExe = (Get-Process -Id $PID).Path
    $result = & {
        $ErrorActionPreference = 'Continue'
        $lines = @(& $psExe -NoProfile -ExecutionPolicy Bypass -File $Script @ScriptArgs 2>&1 | ForEach-Object { "$_" })
        [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = $lines }
    }
    return $result
}

function Get-ProcessesUnder {
    # The processes of a folder, as Win32_Process objects: the exe is under it, or the command line has --user-data-dir with a path under it
    # (a browser on a copied profile), plus every descendant of those. -Processes is the seam of the self-test; nothing else is ever returned.
    param([string]$Folder, [object[]]$Processes = $null)
    if ([string]::IsNullOrEmpty($Folder)) { return @() }
    if ($null -eq $Processes) { $Processes = @(Get-CimInstance Win32_Process) }
    $needle = $Folder.TrimEnd('\') + '\'
    $selected = @{}
    foreach ($process in $Processes) {
        $commandLine = [string]$process.CommandLine
        $profileArg = $commandLine.IndexOf('--user-data-dir', [StringComparison]::OrdinalIgnoreCase) -ge 0 -and $commandLine.IndexOf($needle, [StringComparison]::OrdinalIgnoreCase) -ge 0
        if ((Test-PathUnderFolder -Path $process.ExecutablePath -Folder $Folder) -or $profileArg) { $selected[[int]$process.ProcessId] = $process }
    }
    do {
        $added = $false
        foreach ($process in $Processes) {
            if (-not $selected.ContainsKey([int]$process.ProcessId) -and $selected.ContainsKey([int]$process.ParentProcessId) -and [int]$process.ProcessId -ne [int]$process.ParentProcessId) {
                $selected[[int]$process.ProcessId] = $process
                $added = $true
            }
        }
    } while ($added)
    return @($selected.Values)
}

function Stop-ProcessesUnder {
    # Kills only what Get-ProcessesUnder returns (with their trees). Never anything else.
    param([string]$Folder)
    foreach ($process in @(Get-ProcessesUnder -Folder $Folder)) {
        & { $ErrorActionPreference = 'Continue'; try { & taskkill.exe /PID $process.ProcessId /T /F 2>&1 | Out-Null } catch { } }
    }
    return (Wait-For -Seconds 15 -Condition { @(Get-ProcessesUnder -Folder $Folder).Count -eq 0 })
}

function Get-MediaStationProcessesUnder {
    param([string]$Folder)
    return @(Get-ProcessesUnder -Folder $Folder | Where-Object { [string]$_.Name -ieq 'MediaStation.exe' })
}

function Find-SupervisorPair {
    # The supervisor (`--supervise` in its command line) of the folder and its child, as Win32_Process objects, or $null for what is not there yet.
    param([string]$Folder)
    $all = @(Get-MediaStationProcessesUnder -Folder $Folder)
    $supervisor = @($all | Where-Object { ([string]$_.CommandLine) -match '--supervise' }) | Select-Object -First 1
    $child = $null
    if ($null -ne $supervisor) { $child = @($all | Where-Object { [int]$_.ParentProcessId -eq [int]$supervisor.ProcessId }) | Select-Object -First 1 }
    return [pscustomobject]@{ Supervisor = $supervisor; Child = $child; All = $all }
}

function Get-ParentageProblems {
    # S and C are Win32_Process-like objects: ProcessId, ParentProcessId, ExecutablePath, CommandLine.
    param([object]$Supervisor, [object]$Child, [string]$VersionDir, [object[]]$ChildrenOfSupervisor)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not (Test-PathUnderFolder -Path $Supervisor.ExecutablePath -Folder $VersionDir)) { $problems.Add('supervisor: the exe is not in the version folder') }
    if (-not (Test-PathUnderFolder -Path $Child.ExecutablePath -Folder $VersionDir)) { $problems.Add('child: the exe is not in the version folder') }
    if ([int]$Child.ParentProcessId -ne [int]$Supervisor.ProcessId) { $problems.Add("child: ParentProcessId $($Child.ParentProcessId), expected the supervisor $($Supervisor.ProcessId)") }
    if ([string]$Child.CommandLine -match '--supervise') { $problems.Add('child: the command line has --supervise') }
    if (@($ChildrenOfSupervisor).Count -ne 1) { $problems.Add("supervisor: $(@($ChildrenOfSupervisor).Count) child processes, expected 1") }
    return $problems.ToArray()
}

function Get-TaskFacts {
    # Reads only the task of that exact name.
    param([string]$TaskName)
    $task = Get-ScheduledTask -TaskName $TaskName
    $triggers = @($task.Triggers)
    $actions = @($task.Actions)
    return [pscustomobject]@{
        TriggerClasses = @($triggers | ForEach-Object { $_.CimClass.CimClassName })
        TriggerUser = if ($triggers.Count -gt 0) { [string]$triggers[0].UserId } else { '' }
        ActionCount = $actions.Count
        Execute = if ($actions.Count -gt 0) { [string]$actions[0].Execute } else { '' }
        Arguments = if ($actions.Count -gt 0) { [string]$actions[0].Arguments } else { '' }
        WorkingDirectory = if ($actions.Count -gt 0) { [string]$actions[0].WorkingDirectory } else { '' }
        LogonType = [string]$task.Principal.LogonType
        RunLevel = [string]$task.Principal.RunLevel
        TimeLimit = [string]$task.Settings.ExecutionTimeLimit
        Priority = [int]$task.Settings.Priority
        MultipleInstances = [string]$task.Settings.MultipleInstances
    }
}

function Get-TaskProblems {
    # Facts of the test task (see Get-TaskFacts): one at-logon trigger of the user, one `--supervise` action, the kiosk settings.
    param([object]$Facts, [string]$ExePath, [string]$VersionDir, [string]$User)
    $problems = New-Object System.Collections.Generic.List[string]
    if (@($Facts.TriggerClasses).Count -ne 1 -or @($Facts.TriggerClasses)[0] -cne 'MSFT_TaskLogonTrigger') { $problems.Add("task: triggers [$(@($Facts.TriggerClasses) -join ',')], expected one MSFT_TaskLogonTrigger") }
    elseif ([string]$Facts.TriggerUser -ine $User) { $problems.Add("task: the trigger is for '$($Facts.TriggerUser)', expected '$User'") }
    if ([int]$Facts.ActionCount -ne 1) { $problems.Add("task: $($Facts.ActionCount) actions, expected 1") }
    else {
        if (([string]$Facts.Execute).Trim('"') -ine $ExePath) { $problems.Add("task: action runs '$($Facts.Execute)', expected '$ExePath'") }
        if ([string]$Facts.Arguments -cne '--supervise') { $problems.Add("task: action arguments '$($Facts.Arguments)', expected exactly --supervise") }
        if (([string]$Facts.WorkingDirectory).Trim('"').TrimEnd('\') -ine $VersionDir.TrimEnd('\')) { $problems.Add("task: working directory '$($Facts.WorkingDirectory)', expected '$VersionDir'") }
    }
    if ([string]$Facts.LogonType -cne 'Interactive') { $problems.Add("task: logon type '$($Facts.LogonType)', expected Interactive") }
    if ([string]$Facts.RunLevel -cne 'Limited') { $problems.Add("task: run level '$($Facts.RunLevel)', expected Limited") }
    if ([string]$Facts.TimeLimit -cne 'PT0S') { $problems.Add("task: execution time limit '$($Facts.TimeLimit)', expected PT0S (none)") }
    if ([int]$Facts.Priority -ne 4) { $problems.Add("task: priority $($Facts.Priority), expected 4") }
    if ([string]$Facts.MultipleInstances -cne 'IgnoreNew') { $problems.Add("task: multiple instances '$($Facts.MultipleInstances)', expected IgnoreNew") }
    return $problems.ToArray()
}

function Get-SupervisorPidSince {
    # The pid of the newest `start` entry with --supervise in args written since $Since, or 0 (read from the context's LogsDir, as Get-RunEntries does).
    param([DateTimeOffset]$Since)
    $files = @(Get-ChildItem -LiteralPath ([string]$script:Context.LogsDir) -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2)
    $found = 0
    foreach ($file in $files) {
        foreach ($line in (Read-LogLines -Path $file.FullName)) {
            if (-not $line.Contains('"msg":"start"') -or -not $line.Contains('--supervise')) { continue }
            try { $entry = $line | ConvertFrom-Json } catch { continue }
            if ((ConvertTo-UtcOffset $entry.ts) -ge $Since) { $found = [int]$entry.data.pid }
        }
    }
    return $found
}

function Write-CheckConfig {
    # A config\ of the check's own under <DataRoot>: apps.json with only the given tiles, input.json and settings.json from tools/samples/config.
    # None of the tiles may share an appId, a cdpPort or a profile with the user's apps.json. UTF-8 without BOM.
    param([string]$DataRoot, [object[]]$Apps)
    $configDir = Join-Path $DataRoot 'config'
    [void](New-Item -ItemType Directory -Path $configDir -Force)
    $samples = Join-Path $PSScriptRoot 'samples\config'
    $json = [ordered]@{ apps = @($Apps) } | ConvertTo-Json -Depth 8
    [System.IO.File]::WriteAllText((Join-Path $configDir 'apps.json'), $json, $script:Utf8)
    foreach ($name in @('input.json', 'settings.json')) { Copy-Item -LiteralPath (Join-Path $samples $name) -Destination (Join-Path $configDir $name) -Force }
}

function Get-InstallJsonProblems {
    # install.json of a check install (AD-17): schemaVersion 1, dataRoot only when -DataRoot is given (and then exactly it), taskName, UTF-8 without BOM.
    param([string]$Path, [string]$DataRoot = '', [string]$TaskName)
    $problems = New-Object System.Collections.Generic.List[string]
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return @("install.json: no file at $Path") }
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) { $problems.Add('install.json: the file starts with a BOM') }
    try { $json = [System.Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xFEFF) | ConvertFrom-Json }
    catch { return @("install.json: not valid JSON ($($_.Exception.Message))") }
    $names = @($json.PSObject.Properties | ForEach-Object { $_.Name })
    if ($names -notcontains 'schemaVersion' -or ($json.schemaVersion -isnot [int] -and $json.schemaVersion -isnot [long]) -or [int]$json.schemaVersion -ne 1) { $problems.Add("install.json: schemaVersion '$($json.schemaVersion)', expected the number 1") }
    if ([string]::IsNullOrEmpty($DataRoot)) {
        if ($names -contains 'dataRoot') { $problems.Add("install.json: dataRoot '$($json.dataRoot)' although none was asked for") }
    }
    elseif ($names -notcontains 'dataRoot') { $problems.Add("install.json: no dataRoot, expected '$DataRoot'") }
    elseif (([string]$json.dataRoot).TrimEnd('\') -ine $DataRoot.TrimEnd('\')) { $problems.Add("install.json: dataRoot '$($json.dataRoot)', expected '$DataRoot'") }
    if ($names -notcontains 'taskName' -or [string]$json.taskName -cne $TaskName) { $problems.Add("install.json: taskName '$($json.taskName)', expected '$TaskName'") }
    return $problems.ToArray()
}

function Get-UserLogStartProblems {
    # The user's own log must hold no `start` entry of the check's processes: the check runs in its own data root. -Lines is the seam of the self-test.
    param([string]$LogsDir = '', [string[]]$Lines = $null, [DateTimeOffset]$Since, [int[]]$Pids)
    $problems = New-Object System.Collections.Generic.List[string]
    if ($null -eq $Lines) {
        $Lines = @()
        if ($LogsDir.Length -gt 0 -and (Test-Path -LiteralPath $LogsDir -PathType Container)) {
            foreach ($file in @(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2)) { $Lines += @(Read-LogLines -Path $file.FullName) }
        }
    }
    foreach ($line in $Lines) {
        if (-not $line.Contains('"msg":"start"')) { continue }
        try { $entry = $line | ConvertFrom-Json } catch { continue }
        if ([string]$entry.msg -cne 'start') { continue }
        if ((ConvertTo-UtcOffset $entry.ts) -lt $Since) { continue }
        if ($Pids -contains [int]$entry.data.pid) { $problems.Add("the user's log has a start entry of pid $($entry.data.pid) at $($entry.ts)") }
    }
    return $problems.ToArray()
}

function Copy-NetflixProfile {
    # A copy of the user's Netflix browser profile for a check (read only on the source): the caches stay out, so does everything that locks.
    param([string]$Source, [string]$Destination)
    $excluded = @('Cache', 'Code Cache', 'GPUCache', 'CacheStorage', 'DawnCache', 'DawnGraphiteCache', 'DawnWebGPUCache', 'GraphiteDawnCache', 'ShaderCache', 'GrShaderCache', 'GPUPersistentCache', 'component_crx_cache', 'extensions_crx_cache')
    $arguments = @($Source, $Destination, '/E', '/XJ', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS', '/NP', '/XD') + $excluded + @('/XF', 'lockfile', 'SingletonLock', 'SingletonCookie', 'SingletonSocket')
    $null = & robocopy @arguments
    # Robocopy exit codes below 8 mean success.
    $code = $LASTEXITCODE
    $global:LASTEXITCODE = 0
    if ($code -ge 8) { throw "robocopy exit code $code" }
}

function Get-StartPids {
    # The pids of every `start` entry in the log files of a folder (the two newest, as Get-RunEntries reads them): the processes a check's own data root saw.
    param([string]$LogsDir)
    $found = New-Object System.Collections.Generic.List[int]
    if ([string]::IsNullOrEmpty($LogsDir) -or -not (Test-Path -LiteralPath $LogsDir -PathType Container)) { return @() }
    foreach ($file in @(Get-ChildItem -LiteralPath $LogsDir -Filter 'mediastation-*.jsonl' | Sort-Object Name | Select-Object -Last 2)) {
        foreach ($line in (Read-LogLines -Path $file.FullName)) {
            if ($line.Contains('"msg":"start"') -and $line -match '"msg":"start".*"pid":(\d+)') { $found.Add([int]$Matches[1]) }
        }
    }
    return $found.ToArray()
}

# --- Adoption window checks (ticket 11.5): shared by tools/check-browserhost-adopt.ps1 and tools/check-supervise.ps1 ---

# The slow start page of a check is not a server (ticket 11.5, decision of 2026-11-25, AD-13 "Wlasne CDP kontroli"): the check starts its own Edge with
# the list of BrowserLaunch.BuildArguments, holds the document request of the page's start URL with a CDP Fetch interceptor of its own and answers it after
# a delay. The start URL is `https://<service>.mediastation.invalid/` (RFC 6761: it resolves nowhere), so nothing leaves the machine, no certificate and
# no Edge policy is needed, and the product is not changed (DriverManifest.Parse stays https-only).

function Get-SlowPageOrigin {
    # The one origin of the manifest of a check's page and of its interceptor.
    param([string]$Service)
    return "https://$Service.mediastation.invalid"
}

function Write-SlowPageDriver {
    # The driver manifest of a check's page: `matches` and `startUrl` on the origin of Get-SlowPageOrigin, which DriverManifest.Parse accepts as it is.
    param([string]$AppDir, [string]$Service)
    $origin = Get-SlowPageOrigin -Service $Service
    $folder = Join-Path $AppDir ('page\drivers\' + $Service)
    [void](New-Item -ItemType Directory -Path $folder -Force)
    $manifest = [ordered]@{ service = $Service; matches = @("$origin/*"); startUrl = "$origin/"; driverVersion = '0.0.0' }
    [System.IO.File]::WriteAllText((Join-Path $folder 'manifest.json'), ($manifest | ConvertTo-Json -Depth 4), $script:Utf8)
    return (Join-Path $folder 'manifest.json')
}

function Get-CheckBrowserArguments {
    # BrowserLaunch.BuildArguments(profileDir, cdpPort) of src/MediaStation.App/Hosts/Browser/BrowserLaunch.cs, item by item in its order: the profile, the
    # CDP port, no first run, no default browser check, autoplay, --kiosk, InitialUrl last. check-checks-module.ps1 compares this list with the source.
    # The list comes out item by item, so callers wrap the call in @().
    param([string]$ProfileDir, [int]$Port)
    return @("--user-data-dir=$ProfileDir", "--remote-debugging-port=$Port", '--no-first-run', '--no-default-browser-check', '--autoplay-policy=no-user-gesture-required', '--kiosk', 'about:blank')
}

function Join-CheckCommandLine {
    # One command line from the arguments: an argument with a space is quoted whole.
    param([string[]]$Arguments)
    return (@($Arguments | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' ')
}

function Test-TcpPortListening {
    # .NET instead of Get-NetTCPConnection: no CIM module, the same in both editions.
    param([int]$Port)
    return (@([System.Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners() | Where-Object { $_.Port -eq $Port }).Count -gt 0)
}

function Get-UserCdpPorts {
    # The cdpPort of every tile in the user's apps.json: read only; no file, an unreadable one or no tiles give none.
    param([string]$ConfigDir)
    if ([string]::IsNullOrEmpty($ConfigDir)) { return @() }
    $path = Join-Path $ConfigDir 'apps.json'
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { return @() }
    try { $json = [System.IO.File]::ReadAllText($path) | ConvertFrom-Json } catch { return @() }
    if ($null -eq $json -or $null -eq $json.apps) { return @() }
    return @($json.apps | Where-Object { $null -ne $_.cdpPort } | ForEach-Object { [int]$_.cdpPort })
}

function Get-CdpJson {
    # One GET of a CDP HTTP endpoint (`/json/version`, `/json/list`) on the loopback. A list comes out item by item in both editions
    # (Windows PowerShell 5.1 emits a JSON array as one object), so callers wrap the call in @().
    param([string]$Url)
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { $text = $client.DownloadString($Url) } finally { $client.Dispose() }
    $parsed = $text | ConvertFrom-Json
    return $parsed
}

function Select-CdpPageTarget {
    # The one choice of the page target of a CDP list (DW-409), the rule of selectPageTarget in tools/cdp.mjs. The cases of both functions are one table,
    # tools/fixtures/cdp-targets.json: change the table and both functions together. -Targets is the parsed `/json/list` (in both editions: an array, or
    # its items). Only a target whose `type` is `page` counts (the case counts). The one whose `url` is `about:blank` wins. Without it the first whose
    # `url` is a string and starts with neither `edge://` (the sync dialog of a fresh profile in Edge 158) nor `devtools://` wins. $null is an empty list,
    # and a $null item is no target and does not count. No such target is an error with the count of targets and of pages: the caller must not guess.
    # Returns the target object as it is, with its webSocketDebuggerUrl.
    param([object[]]$Targets)
    # ForEach-Object { $_ } unrolls a list that Windows PowerShell 5.1 passes as one object.
    $all = @($Targets | ForEach-Object { $_ } | Where-Object { $null -ne $_ })
    $pages = @($all | Where-Object { [string]$_.type -ceq 'page' })
    $found = $pages | Where-Object { $_.url -is [string] -and $_.url -ceq 'about:blank' } | Select-Object -First 1
    if ($null -eq $found) {
        $found = $pages | Where-Object {
            $_.url -is [string] -and -not $_.url.StartsWith('edge://', [StringComparison]::Ordinal) -and -not $_.url.StartsWith('devtools://', [StringComparison]::Ordinal)
        } | Select-Object -First 1
    }
    if ($null -eq $found) { throw "Select-CdpPageTarget: no page target among $($all.Count) targets ($($pages.Count) of type page)" }
    return $found
}

function Select-SinglePageTarget {
    # The one page target of a CDP list, or an error (DW-467): the rule of the fetch interceptor, older than Select-CdpPageTarget and stricter. -Targets is the parsed `/json/list`
    # (in both editions: an array, or its items). Only a target whose `type` is `page` counts (the case counts) and whose `url` is a string that starts with neither `edge://` nor
    # `devtools://` (Ordinal). Exactly one such target is the choice. None, or more than one, is an error with the count of targets and of pages: the caller must not guess, because
    # a browser with `about:blank` and a page of the service has two pages and the interceptor would hold the requests of the wrong one. $null is an empty list, and a $null item
    # is no target and does not count. Returns the target object as it is, with its webSocketDebuggerUrl. Select-CdpPageTarget, which prefers `about:blank`, is not changed.
    param([object[]]$Targets)
    # ForEach-Object { $_ } unrolls a list that Windows PowerShell 5.1 passes as one object.
    $all = @($Targets | ForEach-Object { $_ } | Where-Object { $null -ne $_ })
    $pages = @($all | Where-Object {
            [string]$_.type -ceq 'page' -and $_.url -is [string] -and -not $_.url.StartsWith('edge://', [StringComparison]::Ordinal) -and -not $_.url.StartsWith('devtools://', [StringComparison]::Ordinal)
        })
    if ($pages.Count -ne 1) { throw "Select-SinglePageTarget: no single page target among $($all.Count) targets ($($pages.Count) pages outside edge:// and devtools://)" }
    return $pages[0]
}

function Select-PageTargets {
    # Every page target of a CDP list (DW-468), for a check that needs the list or its own count: the rule of Select-SinglePageTarget with no count. Only a target whose `type` is `page`
    # counts (the case counts) and whose `url` is a string that starts with neither `edge://` nor `devtools://` (Ordinal). With -IncludeNewTab `edge://newtab/` counts too: the adoption check
    # waits for that page of the browser. It never throws; $null is an empty list and a $null item is no target. A list comes out item by item, so callers wrap the call in @().
    param([object[]]$Targets, [switch]$IncludeNewTab)
    # ForEach-Object { $_ } unrolls a list that Windows PowerShell 5.1 passes as one object.
    return @($Targets | ForEach-Object { $_ } | Where-Object {
            $null -ne $_ -and [string]$_.type -ceq 'page' -and $_.url -is [string] -and
            (($IncludeNewTab -and $_.url -ceq 'edge://newtab/') -or
                (-not $_.url.StartsWith('edge://', [StringComparison]::Ordinal) -and -not $_.url.StartsWith('devtools://', [StringComparison]::Ordinal)))
        })
}

function Get-CheckChildEnvironment {
    # The environment that a browser of a check gets (DW-476): -Environment without __COMPAT_LAYER. With that variable msedge.exe starts itself again and the first process
    # ends with code 0. The name is compared as a whole and without the case (Ordinal ignore case): `__COMPAT_LAYER_X` and `X__COMPAT_LAYER` stay. Pure: it returns a new
    # dictionary (Ordinal, the names and the values as they are) and does not change -Environment, which is any IDictionary, such as the Hashtable of
    # [Environment]::GetEnvironmentVariables().
    param([System.Collections.IDictionary]$Environment)
    $child = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
    foreach ($name in @($Environment.Keys)) {
        if ([string]::Equals([string]$name, '__COMPAT_LAYER', [System.StringComparison]::OrdinalIgnoreCase)) { continue }
        $child[[string]$name] = [string]$Environment[$name]
    }
    return , $child
}

function Start-CheckChildProcess {
    # Starts a process of a check, with the environment of this process without __COMPAT_LAYER (Get-CheckChildEnvironment, DW-476). Windows PowerShell 5.1 has no
    # Start-Process -Environment, so each name that the child environment lacks is removed from this process only for the start and is put back in finally: after the call the
    # environment of this process is as before (the script has one thread: no other start sees the gap). Remove-Item on Env: and not [Environment]::SetEnvironmentVariable with $null:
    # PowerShell passes $null to a string parameter as an empty string, and in pwsh 7 (.NET) that sets the variable to an empty value and does not remove it.
    # Start-Process and not ProcessStartInfo with UseShellExecute = $false (review of 4.25, DW-478): that start gives the child every handle of this process that can be inherited, so a
    # browser that survives the cleanup holds open the pipe that the caller of the script reads, and the read waits. -ArgumentList and -WindowStyle are passed to Start-Process only when they are given (Start-Process refuses an empty list).
    # The same function as Start-HeadlessEdgeProcess of tools/check-checks-module.ps1, for the checks. Returns the process.
    # Ticket 6.17: -WorkingDirectory, -RedirectStandardOutput, -RedirectStandardError and -NoNewWindow are passed to Start-Process only when they are given, like the two above. The live run
    # (tools/live-run/start.ps1, Invoke-LiveRunProcess) starts a check, a step of the build and an L5 call with them, so the one place of the __COMPAT_LAYER rule stays here.
    param([string]$FilePath, [string[]]$ArgumentList, [string]$WindowStyle = '', [string]$WorkingDirectory = '', [string]$RedirectStandardOutput = '', [string]$RedirectStandardError = '', [switch]$NoNewWindow)
    $current = [Environment]::GetEnvironmentVariables()
    $child = Get-CheckChildEnvironment -Environment $current
    $startArguments = @{ FilePath = $FilePath; PassThru = $true }
    if ($null -ne $ArgumentList -and $ArgumentList.Count -gt 0) { $startArguments['ArgumentList'] = $ArgumentList }
    if ($WindowStyle -ne '') { $startArguments['WindowStyle'] = $WindowStyle }
    if ($WorkingDirectory -ne '') { $startArguments['WorkingDirectory'] = $WorkingDirectory }
    if ($RedirectStandardOutput -ne '') { $startArguments['RedirectStandardOutput'] = $RedirectStandardOutput }
    if ($RedirectStandardError -ne '') { $startArguments['RedirectStandardError'] = $RedirectStandardError }
    if ($NoNewWindow) { $startArguments['NoNewWindow'] = $true }
    $saved = [ordered]@{}
    try {
        foreach ($name in @($current.Keys)) {
            if (-not $child.ContainsKey([string]$name)) {
                $saved[[string]$name] = [string]$current[$name]
                Remove-Item -LiteralPath "Env:\$name" -ErrorAction SilentlyContinue
            }
        }
        return Start-Process @startArguments
    }
    finally {
        foreach ($name in @($saved.Keys)) { [Environment]::SetEnvironmentVariable([string]$name, [string]$saved[$name]) }
    }
}

function Start-CheckBrowser {
    # The check's own Edge (AD-13 "Bez wyscigu"): started with Get-CheckBrowserArguments on a profile under -CheckFolder and a port of the check's own, up
    # to the one page of Select-SinglePageTarget on `about:blank` (the edge:// sync dialog of a fresh profile does not count, DW-468). MediaStation, started afterwards, adopts it (ProbeExisting) like a browser that outlived a crash. Refuses (throws,
    # starts nothing) when the profile is not under -CheckFolder, when -Port is the cdpPort of a tile of the user's apps.json (-UserConfigDir, read only) or
    # when the port listens. Returns @{ pid; rootPid }: the pid of the process it started and the one browser root on that profile. The browser starts through
    # Start-CheckChildProcess, with no __COMPAT_LAYER in its environment (DW-476).
    param([string]$EdgeExe, [string]$ProfileDir, [int]$Port, [string]$CheckFolder, [string]$UserConfigDir)
    # Full paths: a .. segment or a mixed form must not slip past the containment test below.
    $ProfileDir = [System.IO.Path]::GetFullPath($ProfileDir).TrimEnd('\')
    $CheckFolder = [System.IO.Path]::GetFullPath($CheckFolder).TrimEnd('\')
    if (-not (Test-PathUnderFolder -Path $ProfileDir -Folder $CheckFolder)) { throw "Start-CheckBrowser: the profile $ProfileDir is outside the check's folder $CheckFolder" }
    if (@(Get-UserCdpPorts -ConfigDir $UserConfigDir) -contains $Port) { throw "Start-CheckBrowser: port $Port is a cdpPort in the apps.json of the user" }
    if (Test-TcpPortListening -Port $Port) { throw "Start-CheckBrowser: port $Port is already listening" }
    [void](New-Item -ItemType Directory -Path $ProfileDir -Force)
    $browserArguments = @(Get-CheckBrowserArguments -ProfileDir $ProfileDir -Port $Port)
    $started = Start-CheckChildProcess -FilePath $EdgeExe -ArgumentList (Join-CheckCommandLine -Arguments $browserArguments)
    # The profile ends at a space, the end of the line or a slash: a sibling profile whose name starts with this one is not this profile.
    $profilePattern = '--user-data-dir=' + [regex]::Escape($ProfileDir) + '[\\/]*(\s|$)'
    $findRoots = {
        @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object {
            $_.CommandLine -and $_.CommandLine -notmatch ' --type=' -and $_.CommandLine.Replace('"', '') -match $profilePattern
        })
    }
    $onBlank = Wait-For -Seconds 20 -Condition {
        try {
            [void](Get-CdpJson -Url "http://127.0.0.1:$Port/json/version")
            $page = Select-SinglePageTarget -Targets (Get-CdpJson -Url "http://127.0.0.1:$Port/json/list")
            [string]$page.url -ceq 'about:blank'
        }
        catch { $false }
    }
    $roots = @(& $findRoots)
    if (-not $onBlank -or $roots.Count -ne 1) {
        # Only what this call started: its process and the roots on its profile, each with its tree.
        foreach ($processId in @(@([int]$started.Id) + @($roots | ForEach-Object { [int]$_.ProcessId }) | Select-Object -Unique)) {
            & { $ErrorActionPreference = 'Continue'; try { & taskkill.exe /PID $processId /T /F 2>&1 | Out-Null } catch { } }
        }
        throw "Start-CheckBrowser: no single page on about:blank within 20 s on port $Port (root processes on the profile: $($roots.Count))"
    }
    return [ordered]@{ pid = [int]$started.Id; rootPid = [int]$roots[0].ProcessId }
}

function Get-FetchPausedAction {
    # What the interceptor does with a paused request: `hold` only for a document of -Origin (scheme, host and port, the case of neither counts; any path),
    # `continue` for everything else (another origin, the same host on another scheme, a host with a suffix, any other resource type).
    param([string]$Url, [string]$ResourceType, [string]$Origin)
    if ($ResourceType -cne 'Document') { return 'continue' }
    $uri = $null
    $wanted = $null
    if (-not [Uri]::TryCreate($Url, [UriKind]::Absolute, [ref]$uri)) { return 'continue' }
    if (-not [Uri]::TryCreate($Origin, [UriKind]::Absolute, [ref]$wanted)) { return 'continue' }
    if ($uri.Scheme -ine $wanted.Scheme -or $uri.Host -ine $wanted.Host -or $uri.Port -ne $wanted.Port) { return 'continue' }
    return 'hold'
}

function Start-FetchInterceptor {
    # A process of the check's own that holds the document request of -Origin (AD-13 "Czego kontrola nie robi"): the same edition of PowerShell as the caller,
    # its script written into -ScriptDir (the check's temp folder), the module imported from -ModulePath. It connects to the one page target on -Port that Select-SinglePageTarget
    # gives (DW-467: exactly one page outside edge:// and devtools://, else an error with `no single page target`; it reads /json/list again every 200 ms for -TargetWaitSeconds,
    # 10 by default, because the list of a browser that is starting changes). With -IncludeNewTab (DW-595, case 9a of check-browserhost-adopt.ps1) the choice is the one page of
    # Select-PageTargets -IncludeNewTab, so `edge://newtab/` counts too. It sends Fetch.enable {patterns: [{urlPattern: '<Origin>/*', resourceType: 'Document', requestStage: 'Request'}]} and then writes its ready file. For each
    # Fetch.requestPaused it asks Get-FetchPausedAction: `hold` is answered after -DelayMs with Fetch.fulfillRequest (200, text/html, a small page),
    # `continue` at once with Fetch.continueRequest. It never blocks the receive while it holds (a pending ReceiveAsync, a loop of at most 100 ms) and ends
    # when the socket closes. Every request it saw is a JSON line in -HoldsFile: {url, resourceType, action, pausedAt, answeredAt, heldMs, result:
    # fulfilled|continued|error, error?}. Waits up to 15 s for the ready file, else stops its own pid and throws. Returns @{ pid }.
    # -BodyFile (optional): a UTF-8 file whose text the interceptor reads once, at its start, and answers a held request with; without it the answer is the
    # default `slow page`. The path is resolved and tested here, in the caller's process: a missing file throws before anything starts.
    param([int]$Port, [string]$Origin, [int]$DelayMs = 8000, [string]$ScriptDir, [string]$HoldsFile, [string]$ModulePath = '', [string]$BodyFile = '', [ValidateRange(1, 10)][int]$TargetWaitSeconds = 10, [switch]$IncludeNewTab)
    if ([string]::IsNullOrEmpty($ModulePath)) { $ModulePath = Join-Path $PSScriptRoot 'MediaStation.Checks.psm1' }
    if (-not [string]::IsNullOrEmpty($BodyFile)) {
        if (-not (Test-Path -LiteralPath $BodyFile -PathType Leaf)) { throw "Start-FetchInterceptor: the body file $BodyFile does not exist" }
        $BodyFile = (Resolve-Path -LiteralPath $BodyFile).ProviderPath
    }
    [void](New-Item -ItemType Directory -Path $ScriptDir -Force)
    [void](New-Item -ItemType Directory -Path (Split-Path -Parent $HoldsFile) -Force)
    $scriptPath = Join-Path $ScriptDir 'fetch-interceptor.ps1'
    $readyFile = Join-Path $ScriptDir 'fetch-interceptor.ready'
    $errorFile = Join-Path $ScriptDir 'fetch-interceptor.err.txt'
    foreach ($stale in @($readyFile, $errorFile, $HoldsFile)) { Remove-Item -LiteralPath $stale -Force -ErrorAction SilentlyContinue }
    $interceptor = @'
param([int]$Port, [string]$Origin, [int]$DelayMs, [string]$HoldsFile, [string]$ReadyFile, [string]$ModulePath, [string]$BodyFile = '', [int]$TargetWaitSeconds = 10, [switch]$IncludeNewTab)
$ErrorActionPreference = 'Stop'
Import-Module -Name $ModulePath -Force -DisableNameChecking
$utf8 = New-Object System.Text.UTF8Encoding $false
$none = [System.Threading.CancellationToken]::None
$page = $null
$why = ''
$deadline = [DateTime]::UtcNow.AddSeconds($TargetWaitSeconds)
while ($null -eq $page -and [DateTime]::UtcNow -lt $deadline) {
    $client = New-Object System.Net.WebClient
    $client.Proxy = $null
    try { $targets = $client.DownloadString("http://127.0.0.1:$Port/json/list") | ConvertFrom-Json } catch { $targets = @() } finally { $client.Dispose() }
    try {
        if ($IncludeNewTab) {
            $pages = @(Select-PageTargets -Targets $targets -IncludeNewTab)
            if ($pages.Count -ne 1) { throw "no single page target: $($pages.Count) pages with edge://newtab/ counted" }
            $page = $pages[0]
        }
        else { $page = Select-SinglePageTarget -Targets $targets }
    }
    catch { $why = $_.Exception.Message; Start-Sleep -Milliseconds 200 }
}
if ($null -eq $page) { throw "no single page target on port ${Port}: $why" }
$socket = New-Object System.Net.WebSockets.ClientWebSocket
$socket.Options.Proxy = $null
[void]$socket.ConnectAsync([Uri][string]$page.webSocketDebuggerUrl, $none).GetAwaiter().GetResult()
$script:nextId = 0
function Send-Command {
    param([string]$Method, [hashtable]$Params)
    $script:nextId++
    $bytes = $utf8.GetBytes((@{ id = $script:nextId; method = $Method; params = $Params } | ConvertTo-Json -Compress -Depth 8))
    [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $none).GetAwaiter().GetResult()
    return $script:nextId
}
function Write-Hold {
    param($Record)
    [System.IO.File]::AppendAllText($HoldsFile, ($Record | ConvertTo-Json -Compress -Depth 4) + "`n", $utf8)
}
$bodyText = if ($BodyFile -ne '') { [System.IO.File]::ReadAllText($BodyFile, $utf8) } else { '<!doctype html><html><head><title>slow page</title></head><body>slow page</body></html>' }
$body = [Convert]::ToBase64String($utf8.GetBytes($bodyText))
$pending = New-Object System.Collections.Generic.List[object]
$inflight = @{}
$enableId = Send-Command -Method 'Fetch.enable' -Params @{ patterns = @(@{ urlPattern = "$Origin/*"; resourceType = 'Document'; requestStage = 'Request' }) }
$buffer = New-Object byte[] 262144
$text = New-Object System.Text.StringBuilder
$receive = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $none)
while ($true) {
    $done = $false
    try { $done = $receive.Wait(100) } catch { break }
    if ($done) {
        $received = $receive.Result
        if ($received.MessageType -eq [System.Net.WebSockets.WebSocketMessageType]::Close) { break }
        [void]$text.Append($utf8.GetString($buffer, 0, $received.Count))
        if ($received.EndOfMessage) {
            $message = $text.ToString() | ConvertFrom-Json
            [void]$text.Clear()
            if ($null -ne $message.id) {
                $id = [int]$message.id
                if ($id -eq $enableId) {
                    if ($null -ne $message.error) { throw ('Fetch.enable failed: ' + ($message.error | ConvertTo-Json -Compress)) }
                    [System.IO.File]::WriteAllText($ReadyFile, 'ready', $utf8)
                }
                elseif ($inflight.Contains($id)) {
                    $entry = $inflight[$id]
                    $inflight.Remove($id)
                    $answered = [DateTimeOffset]::UtcNow
                    $entry.record.answeredAt = $answered.ToString('o')
                    $entry.record.heldMs = [int]($answered - $entry.pausedAt).TotalMilliseconds
                    if ($null -ne $message.error) { $entry.record.result = 'error'; $entry.record.error = [string]$message.error.message }
                    else { $entry.record.result = $entry.success }
                    Write-Hold -Record $entry.record
                }
            }
            elseif ([string]$message.method -ceq 'Fetch.requestPaused') {
                $paused = $message.params
                $now = [DateTimeOffset]::UtcNow
                $action = Get-FetchPausedAction -Url ([string]$paused.request.url) -ResourceType ([string]$paused.resourceType) -Origin $Origin
                $record = [ordered]@{ url = [string]$paused.request.url; resourceType = [string]$paused.resourceType; action = $action; pausedAt = $now.ToString('o'); answeredAt = ''; heldMs = 0; result = '' }
                if ($action -ceq 'hold') { $pending.Add(@{ requestId = [string]$paused.requestId; record = $record; pausedAt = $now; due = $now.AddMilliseconds($DelayMs) }) }
                else {
                    $id = Send-Command -Method 'Fetch.continueRequest' -Params @{ requestId = [string]$paused.requestId }
                    $inflight[$id] = @{ record = $record; pausedAt = $now; success = 'continued' }
                }
            }
        }
        $receive = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $none)
    }
    $now = [DateTimeOffset]::UtcNow
    for ($i = $pending.Count - 1; $i -ge 0; $i--) {
        if ($now -lt $pending[$i].due) { continue }
        $held = $pending[$i]
        $pending.RemoveAt($i)
        $id = Send-Command -Method 'Fetch.fulfillRequest' -Params @{ requestId = $held.requestId; responseCode = 200; responseHeaders = @(@{ name = 'Content-Type'; value = 'text/html; charset=utf-8' }); body = $body }
        $inflight[$id] = @{ record = $held.record; pausedAt = $held.pausedAt; success = 'fulfilled' }
    }
}
# The socket closed: what was not answered is an error in the evidence, never silence.
foreach ($held in @($pending)) { $held.record.result = 'error'; $held.record.error = 'the socket closed before the answer'; Write-Hold -Record $held.record }
foreach ($entry in @($inflight.Values)) { $entry.record.result = 'error'; $entry.record.error = 'the socket closed before the reply'; Write-Hold -Record $entry.record }
'@
    [System.IO.File]::WriteAllText($scriptPath, $interceptor, $script:Utf8)
    $exe = if ($PSVersionTable.PSEdition -eq 'Core') { (Get-Process -Id $PID).Path } else { 'powershell.exe' }
    $processArguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $scriptPath, '-Port', [string]$Port, '-Origin', $Origin, '-DelayMs', [string]$DelayMs, '-HoldsFile', $HoldsFile, '-ReadyFile', $readyFile, '-ModulePath', $ModulePath)
    if (-not [string]::IsNullOrEmpty($BodyFile)) { $processArguments += @('-BodyFile', $BodyFile) }
    $processArguments += @('-TargetWaitSeconds', [string]$TargetWaitSeconds)
    if ($IncludeNewTab) { $processArguments += '-IncludeNewTab' }
    $process = Start-Process -FilePath $exe -ArgumentList (Join-CheckCommandLine -Arguments $processArguments) -WindowStyle Hidden -RedirectStandardError $errorFile -PassThru
    $isReady = Wait-For -Seconds 15 -Condition { (Test-Path -LiteralPath $readyFile) -or $process.HasExited }
    if (-not (Test-Path -LiteralPath $readyFile)) {
        $why = ''
        if (Test-Path -LiteralPath $errorFile) {
            # FileShare ReadWrite: when the child ends fast (a wrong list of targets), HasExited can be true while the redirect handle of the child is still open for writing, and
            # [System.IO.File]::ReadAllText (share Read) then fails with a sharing violation and hides the reason.
            $errorStream = New-Object System.IO.FileStream($errorFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, ([System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete))
            try { $why = (New-Object System.IO.StreamReader($errorStream, [System.Text.Encoding]::UTF8, $true)).ReadToEnd().Trim() } finally { $errorStream.Dispose() }
        }
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        throw "Start-FetchInterceptor: not ready within 15 s on port $Port (ready $isReady, exited $($process.HasExited)): $why"
    }
    return [ordered]@{ pid = [int]$process.Id }
}

function Stop-FetchInterceptor {
    # Stops the one process Start-FetchInterceptor started (its pid), nothing else.
    param([int]$InterceptorPid)
    if ($InterceptorPid -gt 0) { Stop-Process -Id $InterceptorPid -Force -ErrorAction SilentlyContinue }
}

function Read-FetchHolds {
    # The lines of a holds file as objects; none for a missing file.
    param([string]$HoldsFile)
    if ([string]::IsNullOrEmpty($HoldsFile) -or -not (Test-Path -LiteralPath $HoldsFile -PathType Leaf)) { return @() }
    $lines = @(Read-LogLines -Path $HoldsFile | Where-Object { $_.Trim().Length -gt 0 })
    return @($lines | ForEach-Object { $_ | ConvertFrom-Json })
}

function Get-FetchHoldProblems {
    # The rule for the holds of a check: exactly -Expected entries that were held (`action: hold`), answered (`result: fulfilled`), for a document of
    # -Origin, at least -MinHeldMs long. Every other entry (continued, an error, another origin, held too short) is a problem of its own. Pure.
    param([object[]]$Holds, [string]$Origin, [int]$Expected, [int]$MinHeldMs)
    $problems = New-Object System.Collections.Generic.List[string]
    $wanted = $null
    [void][Uri]::TryCreate($Origin, [UriKind]::Absolute, [ref]$wanted)
    $good = 0
    foreach ($hold in @($Holds | Where-Object { $null -ne $_ })) {
        $label = '{0} {1}' -f $hold.action, $hold.url
        $uri = $null
        $sameOrigin = $null -ne $wanted -and [Uri]::TryCreate([string]$hold.url, [UriKind]::Absolute, [ref]$uri) -and $uri.Scheme -ieq $wanted.Scheme -and $uri.Host -ieq $wanted.Host -and $uri.Port -eq $wanted.Port
        if ([string]$hold.action -cne 'hold') { $problems.Add("fetch: $label was not held ($($hold.result))") }
        elseif ([string]$hold.result -cne 'fulfilled') { $problems.Add("fetch: $label ended as $($hold.result): $($hold.error)") }
        elseif (-not $sameOrigin) { $problems.Add("fetch: $label is not a document of $Origin") }
        elseif ([int]$hold.heldMs -lt $MinHeldMs) { $problems.Add("fetch: $label was held $($hold.heldMs) ms, expected at least $MinHeldMs") }
        else { $good++ }
    }
    if ($good -ne $Expected) { $problems.Add("fetch: $good held and answered document(s) of $Origin, expected $Expected") }
    return $problems.ToArray()
}

function Get-TrustSnapshot {
    # What a check must leave as it found it (AD-13 "Czego kontrola nie robi"): the thumbprints with subject and DNS names of the certificate stores
    # CurrentUser\Root, CurrentUser\My and LocalMachine\Root, and every name and value under the Edge policy keys of HKCU and HKLM (a missing key is empty).
    # @{ Certificates = @{ Store; Thumbprint; Subject; Dns }; Policies = @{ '<key>|<name>' = '<value>' } }.
    $certificates = New-Object System.Collections.Generic.List[object]
    foreach ($store in @('Cert:\CurrentUser\Root', 'Cert:\CurrentUser\My', 'Cert:\LocalMachine\Root')) {
        foreach ($certificate in @(Get-ChildItem -LiteralPath $store -ErrorAction SilentlyContinue)) {
            $dns = @()
            try { $dns = @($certificate.DnsNameList | ForEach-Object { [string]$_.Unicode }) } catch { $dns = @() }
            $certificates.Add([pscustomobject]@{ Store = $store; Thumbprint = [string]$certificate.Thumbprint; Subject = [string]$certificate.Subject; Dns = $dns })
        }
    }
    $policies = @{}
    foreach ($root in @('HKCU:\SOFTWARE\Policies\Microsoft\Edge', 'HKLM:\SOFTWARE\Policies\Microsoft\Edge')) {
        if (-not (Test-Path -LiteralPath $root)) { continue }
        foreach ($key in @(Get-Item -LiteralPath $root) + @(Get-ChildItem -LiteralPath $root -Recurse -ErrorAction SilentlyContinue)) {
            foreach ($name in @($key.GetValueNames())) { $policies["$($key.Name)|$name"] = (@($key.GetValue($name)) | ForEach-Object { [string]$_ }) -join ',' }
        }
    }
    return [pscustomobject]@{ Certificates = $certificates.ToArray(); Policies = $policies }
}

function Get-TrustProblems {
    # The proof of "no certificate, no policy": every difference in the Edge policies is a problem, and so is an added certificate whose subject or DNS names
    # hold `mediastation`, `.invalid`, `127.0.0.1` or `localhost` (a name a check could have used). Any other added or removed certificate is only a note for
    # the evidence, because Windows updates its root store by itself. Pure: -Before and -After are Get-TrustSnapshot results.
    param([object]$Before, [object]$After)
    $problems = New-Object System.Collections.Generic.List[string]
    $notes = New-Object System.Collections.Generic.List[string]
    $beforePolicies = if ($null -ne $Before.Policies) { $Before.Policies } else { @{} }
    $afterPolicies = if ($null -ne $After.Policies) { $After.Policies } else { @{} }
    foreach ($key in @($afterPolicies.Keys)) {
        if (-not $beforePolicies.Contains($key)) { $problems.Add("an Edge policy was added: $key = $($afterPolicies[$key])") }
        elseif ([string]$beforePolicies[$key] -cne [string]$afterPolicies[$key]) { $problems.Add("an Edge policy changed: $key from '$($beforePolicies[$key])' to '$($afterPolicies[$key])'") }
    }
    foreach ($key in @($beforePolicies.Keys)) {
        if (-not $afterPolicies.Contains($key)) { $problems.Add("an Edge policy was removed: $key") }
    }
    $beforeCertificates = @($Before.Certificates | Where-Object { $null -ne $_ })
    $afterCertificates = @($After.Certificates | Where-Object { $null -ne $_ })
    $beforeKeys = @{}
    foreach ($certificate in $beforeCertificates) { $beforeKeys["$($certificate.Store)|$($certificate.Thumbprint)"] = $true }
    $afterKeys = @{}
    foreach ($certificate in $afterCertificates) { $afterKeys["$($certificate.Store)|$($certificate.Thumbprint)"] = $true }
    foreach ($certificate in $afterCertificates) {
        if ($beforeKeys.Contains("$($certificate.Store)|$($certificate.Thumbprint)")) { continue }
        $names = (@([string]$certificate.Subject) + @($certificate.Dns | ForEach-Object { [string]$_ })) -join ' '
        $label = "$($certificate.Store) $($certificate.Thumbprint) '$($certificate.Subject)'"
        if ($names -match '(?i)mediastation|\.invalid|127\.0\.0\.1|localhost') { $problems.Add("a certificate was added: $label") }
        else { $notes.Add("a certificate was added (not a name of the check): $label") }
    }
    foreach ($certificate in $beforeCertificates) {
        if (-not $afterKeys.Contains("$($certificate.Store)|$($certificate.Thumbprint)")) { $notes.Add("a certificate was removed: $($certificate.Store) $($certificate.Thumbprint) '$($certificate.Subject)'") }
    }
    return [pscustomobject]@{ Problems = $problems.ToArray(); Notes = $notes.ToArray() }
}

$script:DroppedMessages = @('pageActionDropped', 'pageBackDropped', 'pagePauseDropped', 'pagePrepareCloseDropped', 'pageOskDropped')
$script:PageNotReached = @('noSession', 'noChannel', 'noRuntime', 'sendFailed')

function Get-DropEntryProblems {
    # The rule of the five `page*Dropped` entries (ticket 11.5, DW-216, AD-14): each has `result`, the real result of the delivery; `reason: adoptionPending`
    # stands only for a result of "page not reached" and is `info`; any other reason is the result itself.
    param([object[]]$Entries)
    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($entry in @($Entries | Where-Object { $null -ne $_ -and $script:DroppedMessages -ccontains [string]$_.msg })) {
        $data = $entry.data
        $label = '{0} {1}' -f $entry.msg, ($data | ConvertTo-Json -Compress -Depth 3)
        $result = if ($null -ne $data -and $null -ne $data.result) { [string]$data.result } else { '' }
        $reason = if ($null -ne $data -and $null -ne $data.reason) { [string]$data.reason } else { '' }
        if ($result.Length -eq 0) { $problems.Add("$label has no result"); continue }
        if ($reason -ceq 'adoptionPending') {
            if ([string]$entry.level -cne 'info') { $problems.Add("$label is $($entry.level), expected info") }
            if ($script:PageNotReached -cnotcontains $result) { $problems.Add("$label`: reason adoptionPending for a result of a live page") }
        }
        elseif ($reason -cne $result) { $problems.Add("$label`: reason is not the result") }
    }
    return $problems.ToArray()
}

function Get-AdoptionWindowProblems {
    # What an adoption window must leave in a log (ticket 11.5, DW-190, DW-191, DW-192): no warn from the entries a command sent in the window can
    # end with, and every `backTimeout` of the app on info with `reason: adoptionPending`. Returns the problems and the facts the check keeps in its
    # evidence: the branch of OK (`starting`: the tile left Starting for a window, `resumed`: Background to Foreground, `none`: the tile never took OK)
    # and how many `backTimeout` and `*Dropped` entries carried the adoption reason.
    param([object[]]$Entries, [string]$AppId)
    $problems = New-Object System.Collections.Generic.List[string]
    $watched = @('backTimeout', 'pauseResolved', 'closeResolved', 'adoptionWindowExpired') + $script:DroppedMessages
    $backTimeouts = 0
    $dropped = 0
    $branch = 'none'
    foreach ($entry in @($Entries | Where-Object { $null -ne $_ -and $null -ne $_.data -and [string]$_.data.appId -ceq $AppId })) {
        $msg = [string]$entry.msg
        if ($msg -ceq 'appStateChanged') {
            if ($branch -ceq 'none' -and [string]$entry.data.from -ceq 'starting' -and @('foreground', 'background') -ccontains [string]$entry.data.to) { $branch = 'starting' }
            elseif ($branch -ceq 'none' -and [string]$entry.data.from -ceq 'background' -and [string]$entry.data.to -ceq 'foreground') { $branch = 'resumed' }
            continue
        }
        if ($watched -cnotcontains $msg) { continue }
        $level = [string]$entry.level
        $label = '{0} {1}' -f $msg, ($entry.data | ConvertTo-Json -Compress -Depth 3)
        if (@('warn', 'error') -ccontains $level) { $problems.Add("$label is $level in the adoption window") }
        if ($msg -ceq 'backTimeout') {
            $backTimeouts++
            if ($level -cne 'info' -or [string]$entry.data.reason -cne 'adoptionPending') { $problems.Add("$label is not info with reason adoptionPending") }
        }
        elseif ($script:DroppedMessages -ccontains $msg -and [string]$entry.data.reason -ceq 'adoptionPending') { $dropped++ }
    }
    return [pscustomobject]@{ Problems = $problems.ToArray(); Branch = $branch; BackTimeouts = $backTimeouts; Dropped = $dropped }
}

# --- Host checks (ticket 11.21): the helpers the Moonlight, audio-tile, home and tracer checks each copied ---

function Test-TcpPort {
    # True when a TCP connection to -HostName:-Port opens within -TimeoutMilliseconds (a name that does not resolve and a refused port give $false).
    # It connects to a host that may be another machine (Sunshine); Test-TcpPortListening reads the local table of listening sockets.
    # Moved from check-home-s10.ps1 (ticket 11.21); the copies of check-moonlight-host, check-moonlight-return, check-audio-tiles and probe-moonlight-quit had the limit 2000 fixed.
    param(
        [string]$HostName,
        [int]$Port,
        [int]$TimeoutMilliseconds = 2000
    )
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $task = $client.ConnectAsync($HostName, $Port)
        return ($task.Wait($TimeoutMilliseconds) -and $client.Connected)
    }
    catch { return $false }
    finally { $client.Dispose() }
}

function Get-WindowClass {
    # The window class name of a handle, '' for no window (a handle that is gone gives '' too).
    # Moved from check-home-s10.ps1 (ticket 11.21); the copies of check-moonlight-host, check-moonlight-return and check-audio-tiles had no guard for Zero, and GetClassNameW of Zero gives '' as well.
    param([IntPtr]$Handle)
    if ($Handle -eq [IntPtr]::Zero) { return '' }
    $text = New-Object System.Text.StringBuilder 256
    [void][MediaStationChecks.WindowClassNative]::GetClassNameW($Handle, $text, 256)
    return $text.ToString()
}

function Read-StandInEvents {
    # The events a stand-in app wrote (one JSON object per line); the file is read while the window may still append to it, so a line that
    # is not complete yet is skipped (the next read, from the start of the file, has it). No file gives no events.
    # Moved from check-moonlight-return.ps1 (ticket 11.21); the copy of check-moonlight-host used Get-Content and threw on a half-written line.
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    $stream = [System.IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
    $events = @()
    foreach ($line in ($text -split "`n")) {
        if ($line.Trim().Length -eq 0) { continue }
        try { $events += ($line | ConvertFrom-Json) } catch { }
    }
    return $events
}

function Get-UnexpectedLogProblems {
    # One problem line per warn or error entry that is not expected. A warn or error is expected when its message is in -Allowed, or when it is a
    # `commandFailed` whose `errorCode` is in -AllowedCommandErrors (the Orchestrator logs the host's CommandFailed(WindowNotFound) as warn `commandFailed`),
    # or, with -AllowFailedState, when it is the warn `appStateChanged` to `failed` (Test-FailedStateEntry, by `data.to`, not by name).
    # Moved from check-moonlight-host.ps1 (ticket 11.21); the copies of check-moonlight-return and check-audio-tiles had only -Allowed, which is the default of the two other parameters.
    param([object[]]$Entries, [string[]]$Allowed, [string[]]$AllowedCommandErrors = @(), [switch]$AllowFailedState)
    return @($Entries | Where-Object { $_.level -in @('warn', 'error') -and $Allowed -notcontains $_.msg -and -not ($_.msg -eq 'commandFailed' -and $AllowedCommandErrors -contains [string]$_.data.errorCode) -and -not ($AllowFailedState -and (Test-FailedStateEntry -Entry $_)) } | ForEach-Object { 'unexpected log {0}: {1} {2}' -f $_.level, $_.msg, ($_.data | ConvertTo-Json -Compress -Depth 4) })
}

function Get-Mark {
    # Phase marker: the number of the run's entries so far; Get-Since returns only what the phase added.
    # Moved from check-moonlight-host, check-moonlight-return, check-browserhost-restart and check-native-tracer (ticket 11.21). -App needs an Id (the process id of the app).
    param($App)
    return @(Get-RunEntries -ProcessId $App.Id).Count
}

function Get-Since {
    # The entries of the run since a Get-Mark (-Msg: only that message); the same as Get-RunEntriesSince with the process id of -App.
    # Moved from check-moonlight-host, check-moonlight-return, check-browserhost-restart and check-native-tracer (ticket 11.21).
    param($App, [int]$Mark, [string]$Msg = '')
    return Get-RunEntriesSince -ProcessId $App.Id -Mark $Mark -Msg $Msg
}

function Get-FileState {
    # Hash of a file or 'absent'; the files of a run are compared by it before and after.
    # Moved from check-moonlight-return.ps1 (ticket 11.19, DW-353); the copy of check-audio-tiles.ps1 had no caller and is gone.
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return 'absent' }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash([System.IO.File]::ReadAllBytes($Path))).Replace('-', '') } finally { $sha.Dispose() }
}

function Get-LastRule {
    # The last `audioRuleApplied` of a root pid in the entries (the rule that stands at the end of the step), or $null.
    # Moved from check-moonlight-return.ps1 and check-audio-tiles.ps1 (ticket 11.19).
    param([object[]]$Entries, [int]$RootPid)
    return @($Entries | Where-Object { $_.msg -eq 'audioRuleApplied' -and [int]$_.data.rootPid -eq $RootPid }) | Select-Object -Last 1
}

function New-Found {
    # An empty list of problems for one step; the comma keeps PowerShell from unrolling the empty list to $null.
    # Moved from check-install, check-supervise, check-smoke, check-hotfix-driver and check-update (ticket 11.19).
    return , (New-Object System.Collections.Generic.List[string])
}

function Get-CheckEdgeExe {
    # The first msedge.exe of the usual places; '' when Edge is not installed.
    # Moved from check-supervise.ps1 (ticket 11.19); check-hotfix-driver.ps1 had the same code as Get-EdgeExe.
    foreach ($root in @($env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:LOCALAPPDATA)) {
        if ([string]::IsNullOrEmpty($root)) { continue }
        $path = Join-Path $root 'Microsoft\Edge\Application\msedge.exe'
        if (Test-Path -LiteralPath $path) { return $path }
    }
    return ''
}

function Get-FreePort {
    # A port that was free a moment ago: the OS gives one to a listener on loopback, which is stopped at once.
    # Moved from check-update.ps1 and check-shell-long-title.ps1 (ticket 11.19).
    $probe = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
    $probe.Start()
    try { return ([System.Net.IPEndPoint]$probe.LocalEndpoint).Port } finally { $probe.Stop() }
}

function Complete-Step {
    # One record of a step in the evidence (Add-Jsonl) and one Note line; each problem goes to -Failures as "<step>: <problem>" and to a PROBLEM line.
    # The status is fail with a problem and pass without, unless -Status gives it. -Failures is the list of the calling script.
    # Moved from check-install, check-supervise, check-hotfix-driver and check-update (ticket 11.19); check-smoke keeps its own as Complete-SmokeStep (-Reason, notApplicable).
    param([string]$Name, [System.Collections.Generic.List[string]]$Found, [string]$Detail = '', [string]$Status = '', [Parameter(Mandatory)][AllowEmptyCollection()][System.Collections.Generic.List[string]]$Failures)
    if ($Status.Length -eq 0) { $Status = if ($Found.Count -gt 0) { 'fail' } else { 'pass' } }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); step = $Name; status = $Status; problems = @($Found); detail = $Detail })
    Note ("{0}: {1}" -f $Name, $Status)
    foreach ($problem in $Found) { $Failures.Add("${Name}: $problem"); Note "  PROBLEM: $problem" }
}

# --- The STEP line (AD-22): one line per declared step of a live check. The format has this one home. ---
# `STEP <id> <result>` or `STEP <id> <result> <reason>`, one space between the fields. <id> is an element of the `$Steps` of the check
# (not the `id` of the coverage map, which is `<check>#<id>`). The reason is allowed with NOT-APPLICABLE and COULD-NOT-RUN only.
# An empty reason with these two results is an error: the mode "reason required" is on by default (ticket 6.22 of epic-zywy-bieg-raz-na-epike, AD-22;
# ticket 6.1 added the mode, off by default). A check that has no reason that fits writes FAIL. Get-StepLineProblems reports such a line; Write-StepResult
# does not stop the run on it: it writes the step as FAIL with a PROBLEM line (backlog-50, DW-497). -RequireReason forces the mode for one call;
# $script:StepReasonRequired = $false (only a test does this, and restores $true) turns it off.
# One result for each reason (AD-22, "Powody od 6.22"; ticket 6.23). COULD-NOT-RUN: limit, no-session, no-profile, lock, busy, locked, user-returned,
# foreground-refused, no-build and not-under-runner (ticket 6.13, AD-21: a live run outside tools/live-run.ps1 with no -Manual). NOT-APPLICABLE:
# no-hardware:<kind>, needs-person, not-selected and no-content. A pair that is not in this table is a
# field problem, with the mode on or off. The table is $script:NotApplicableReasons and Get-StepReasonResult.

$script:StepResults = @('PASS', 'FAIL', 'NOT-APPLICABLE', 'COULD-NOT-RUN')
$script:StepReasons = @('limit', 'no-session', 'no-profile', 'lock', 'busy', 'locked', 'user-returned', 'needs-person', 'not-selected', 'no-content', 'foreground-refused', 'no-build', 'not-under-runner')
# The reasons that go with NOT-APPLICABLE besides no-hardware:<kind>. Every other reason of $script:StepReasons goes with COULD-NOT-RUN.
$script:NotApplicableReasons = @('needs-person', 'not-selected', 'no-content')
$script:StepReasonRequired = $true

function Get-StepReasonResult {
    # The one result that goes with a reason (the table above): NOT-APPLICABLE, COULD-NOT-RUN, or '' for an empty reason or a reason that is not on the list.
    param([string]$Reason = '')
    if ($Reason -cmatch '^no-hardware:[a-z0-9][a-z0-9-]*\z') { return 'NOT-APPLICABLE' }
    if ($script:NotApplicableReasons -ccontains $Reason) { return 'NOT-APPLICABLE' }
    if ($script:StepReasons -ccontains $Reason) { return 'COULD-NOT-RUN' }
    return ''
}

function Get-StepFieldProblems {
    # The problems of the three fields of one STEP line; an empty list when they are valid. Shared by Write-StepResult and Get-StepLineProblems.
    # -RequireReason makes an empty reason a problem with NOT-APPLICABLE and COULD-NOT-RUN. This function does not read the setting: the caller passes it.
    param([string]$Id, [string]$Result, [string]$Reason, [switch]$RequireReason)
    $problems = New-Object System.Collections.Generic.List[string]
    # \z, not $: a `$` anchor also matches before a final line feed, and an id or a reason with one would print two lines.
    if ($Id -cnotmatch '^[0-9A-Za-z][0-9A-Za-z-]*\z') { $problems.Add("the step id '$Id' is not a step id (^[0-9A-Za-z][0-9A-Za-z-]*$)") }
    if ($script:StepResults -cnotcontains $Result) { $problems.Add("the result '$Result' is not one of $($script:StepResults -join ', ')") }
    elseif ($Reason.Length -gt 0) {
        if ($Result -ceq 'PASS' -or $Result -ceq 'FAIL') { $problems.Add("the result $Result takes no reason, got '$Reason'") }
        elseif ($script:StepReasons -cnotcontains $Reason -and $Reason -cnotmatch '^no-hardware:[a-z0-9][a-z0-9-]*\z') {
            $problems.Add("the reason '$Reason' is not on the list (no-hardware:<kind>, $($script:StepReasons -join ', '))")
        }
        elseif ((Get-StepReasonResult -Reason $Reason) -cne $Result) {
            $problems.Add("the reason '$Reason' goes with $(Get-StepReasonResult -Reason $Reason), got $Result")
        }
    }
    elseif ($RequireReason -and ($Result -ceq 'NOT-APPLICABLE' -or $Result -ceq 'COULD-NOT-RUN')) {
        $problems.Add("the result $Result needs a reason (no-hardware:<kind>, $($script:StepReasons -join ', '))")
    }
    return $problems.ToArray()
}

function Add-RecordProblem {
    # Adds one problem to a list of problems of a run in the shape of the list: a record { step, message, abort } for a List[object] (check-netflix-dpad), else the text.
    param($List, [string]$Step, [string]$Message)
    if ($List -is [System.Collections.Generic.List[object]]) { [void]$List.Add([pscustomobject]@{ step = $Step; message = $Message; abort = $false }) }
    else { [void]$List.Add($Message) }
}

function Write-ProblemLine {
    # The PROBLEM line of a problem that the module adds itself, on the console and in the evidence log (Note). It never throws, and a line break in the text becomes a space.
    param([string]$Message)
    $line = '  PROBLEM: ' + ($Message -replace '[\r\n]+', ' ')
    try { Note $line }
    catch { try { Write-Host $line } catch { } }
}

function Write-StepResult {
    # Prints one STEP line of a live check.
    # A NOT-APPLICABLE or COULD-NOT-RUN with a valid id and a reason that is not valid (empty in the mode "reason required", not on the list, or of the other result)
    # is an error of the check that does not stop the run (backlog-50, DW-497): the line is `STEP <id> FAIL`, the problem goes to the list of the step record when
    # there is one (a check that reads its VERDICT from that list after the STEP lines counts it), and a PROBLEM line names the step, the result and the cause.
    # Every other field that is not valid throws and prints nothing.
    # -Ledger (a HashSet of the check) makes a second line for the same -Id throw, so a check cannot print one step twice.
    # -RequireReason, or $script:StepReasonRequired, makes an empty reason with NOT-APPLICABLE and COULD-NOT-RUN an error (ticket 6.1).
    param(
        [string]$Id = '',
        [ValidateSet('PASS', 'FAIL', 'NOT-APPLICABLE', 'COULD-NOT-RUN')][string]$Result,
        [string]$Reason = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null,
        [switch]$RequireReason
    )
    $problems = @(Get-StepFieldProblems -Id $Id -Result $Result -Reason $Reason -RequireReason:($RequireReason.IsPresent -or $script:StepReasonRequired))
    # Only the reason is wrong: the id and the result are valid on their own.
    $badReason = $problems.Count -gt 0 -and ($Result -ceq 'NOT-APPLICABLE' -or $Result -ceq 'COULD-NOT-RUN') -and @(Get-StepFieldProblems -Id $Id -Result 'FAIL').Count -eq 0
    if ($problems.Count -gt 0 -and -not $badReason) { throw "Write-StepResult: $($problems -join '; ')" }
    if ($null -ne $Ledger -and -not $Ledger.Add($Id)) { throw "Write-StepResult: the step '$Id' has a STEP line already" }
    if ($badReason) {
        # The STEP line comes first: a list or a log that fails must not take it away.
        Write-Host "STEP $Id FAIL"
        $message = "step '$Id': $Result is written as FAIL: $($problems -join '; ')" -replace '[\r\n]+', ' '
        if ($null -ne $script:StepRecord) { try { Add-RecordProblem -List $script:StepRecord.Problems -Step $Id -Message $message } catch { } }
        Write-ProblemLine -Message $message
        return
    }
    if ($Reason.Length -gt 0) { Write-Host "STEP $Id $Result $Reason" } else { Write-Host "STEP $Id $Result" }
}

function Get-StepLineProblems {
    # Counts the STEP lines of the output of a check against its declared steps: one line for each, none for a step that is not declared,
    # and every line of a valid shape. -Lines is the output (a line without the prefix `STEP ` is not read); -Steps is the `$Steps` of the check.
    # -RequireReason, or $script:StepReasonRequired, makes a NOT-APPLICABLE or COULD-NOT-RUN line with no reason a problem (ticket 6.1).
    param([string[]]$Lines = @(), [string[]]$Steps = @(), [switch]$RequireReason)
    $reasonRequired = $RequireReason.IsPresent -or $script:StepReasonRequired
    $problems = New-Object System.Collections.Generic.List[string]
    # Ordinal keys: a hashtable ignores case, and `STEP 1B` must not count as the declared step `1b`.
    $count = New-Object 'System.Collections.Generic.Dictionary[string,int]' ([System.StringComparer]::Ordinal)
    foreach ($step in $Steps) { $count[$step] = 0 }
    foreach ($line in $Lines) {
        if ($null -eq $line -or -not $line.StartsWith('STEP ', [StringComparison]::Ordinal)) { continue }
        $match = [regex]::Match($line, '^STEP ([^ ]*) ([^ ]*)(?: ([^ ]+))?$')
        if (-not $match.Success) { $problems.Add("the line '$line' is not 'STEP <id> <result> [<reason>]'"); continue }
        $id = $match.Groups[1].Value
        $found = @(Get-StepFieldProblems -Id $id -Result $match.Groups[2].Value -Reason $match.Groups[3].Value -RequireReason:$reasonRequired)
        foreach ($found1 in $found) { $problems.Add("the line '$line': $found1") }
        if ($count.ContainsKey($id)) { $count[$id]++ }
        elseif ($found.Count -eq 0) { $problems.Add("the line '$line' is of a step that is not declared") }
    }
    foreach ($step in $Steps) {
        if ($count[$step] -eq 0) { $problems.Add("step '$step' has no STEP line") }
        elseif ($count[$step] -gt 1) { $problems.Add("step '$step' has $($count[$step]) STEP lines, expected 1") }
    }
    return $problems.ToArray()
}

function Get-StopReason {
    # The rule "stop text -> result and reason" of the live checks, in one place (ticket 6.1, AD-22; moved from the seven copies listed in DW-452:
    # check-audio-tiles, check-netflix-dpad/verdict, check-osk-netflix, check-netflix-pause, check-netflix-playback, check-netflix-screens and check-smoke).
    # Returns [pscustomobject]@{ Result; Reason; Message }. A resource that is missing gives COULD-NOT-RUN with its reason (the Lead tries again); a text about
    # a machine that cannot do it gives NOT-APPLICABLE with no-hardware:<kind>; a product that did not give what the check waited for gives FAIL, with no reason.
    # A text that is not in the table gives FAIL, with no reason and a Message: no text gets a default reason. The first row that fits wins; the match is
    # ordinal and case-sensitive. NOT-APPLICABLE and COULD-NOT-RUN never come without a reason from this function.
    # The four rows after the first fifteen are from ticket 6.22 and changed in ticket 6.23 (AD-22, "Powody od 6.22"): a gate with too few tiles, a skip or
    # next-episode button and a title with no time left are content the account does not give (NOT-APPLICABLE no-content); a foreground lock text of the Moonlight
    # and keyboard checks is a window the check opened or raised and could not keep on top (COULD-NOT-RUN foreground-refused). The last rows are from ticket 6.23:
    # no build (COULD-NOT-RUN no-build), no Moonlight client and no Edge (NOT-APPLICABLE no-hardware:<kind>), a refused elevation (NOT-APPLICABLE needs-person)
    # and two or more MediaStation processes (COULD-NOT-RUN busy; none or one process is a fact of the run: FAIL). The reason not-selected is never in this
    # table: it comes from the parameters of the call.
    param([string]$Text = '')
    $rows = @(
        @{ Prefix = 'the Netflix limit screen is showing'; Result = 'COULD-NOT-RUN'; Reason = 'limit' },
        @{ Prefix = 'limit was seen'; Result = 'COULD-NOT-RUN'; Reason = 'limit' },
        @{ Prefix = 'no Netflix session'; Result = 'COULD-NOT-RUN'; Reason = 'no-session' },
        @{ Prefix = 'no profiles\netflix to copy'; Result = 'COULD-NOT-RUN'; Reason = 'no-profile' },
        @{ Prefix = 'there is no Netflix profile to copy'; Result = 'COULD-NOT-RUN'; Reason = 'no-profile' },
        @{ Prefix = 'foreground.lock still held'; Result = 'COULD-NOT-RUN'; Reason = 'lock' },
        @{ Pattern = '^port [0-9]+ is already listening'; Result = 'COULD-NOT-RUN'; Reason = 'busy' },
        @{ Prefix = 'a browser already holds '; Result = 'COULD-NOT-RUN'; Reason = 'busy' },
        @{ Prefix = 'the stream host does not answer on port'; Result = 'NOT-APPLICABLE'; Reason = 'no-hardware:moonlight-host' },
        @{ Prefix = 'no pageHello within'; Result = 'FAIL'; Reason = '' },
        @{ Prefix = 'restart: no pageHello within'; Result = 'FAIL'; Reason = '' },
        @{ Prefix = 'no cdpConnected within'; Result = 'FAIL'; Reason = '' },
        @{ Prefix = 'restart: no cdpConnected within'; Result = 'FAIL'; Reason = '' },
        @{ Prefix = 'no cards within'; Result = 'FAIL'; Reason = '' },
        @{ Prefix = 'no gate and no cards within'; Result = 'FAIL'; Reason = '' },
        @{ Pattern = '^the gate has [0-9]+ tiles?, so '; Result = 'NOT-APPLICABLE'; Reason = 'no-content' },
        @{ Prefix = 'a skip or next-episode button is showing'; Result = 'NOT-APPLICABLE'; Reason = 'no-content' },
        @{ Pattern = '^no title with [0-9]+ s left '; Result = 'NOT-APPLICABLE'; Reason = 'no-content' },
        @{ Pattern = '^(F1|F4|F5|M1): .*\(foreground lock\)'; Result = 'COULD-NOT-RUN'; Reason = 'foreground-refused' },
        @{ Prefix = 'MediaStation.exe not found'; Result = 'COULD-NOT-RUN'; Reason = 'no-build' },
        @{ Prefix = 'Moonlight.exe not found'; Result = 'NOT-APPLICABLE'; Reason = 'no-hardware:moonlight-client' },
        @{ Prefix = 'no moonlight entry in the real apps.json'; Result = 'NOT-APPLICABLE'; Reason = 'no-hardware:moonlight-client' },
        @{ Prefix = 'the Moonlight client was not found'; Result = 'NOT-APPLICABLE'; Reason = 'no-hardware:moonlight-client' },
        @{ Prefix = 'msedge.exe not found'; Result = 'NOT-APPLICABLE'; Reason = 'no-hardware:edge' },
        @{ Prefix = 'Edge is not installed'; Result = 'NOT-APPLICABLE'; Reason = 'no-hardware:edge' },
        @{ Prefix = 'elevation refused'; Result = 'NOT-APPLICABLE'; Reason = 'needs-person' },
        @{ Pattern = '^expected one MediaStation process, found ([2-9]|[1-9][0-9]+)\.'; Result = 'COULD-NOT-RUN'; Reason = 'busy' }
    )
    foreach ($row in $rows) {
        $fits = if ($row.ContainsKey('Pattern')) { [regex]::IsMatch($Text, $row.Pattern, [System.Text.RegularExpressions.RegexOptions]::CultureInvariant) } else { $Text.StartsWith($row.Prefix, [StringComparison]::Ordinal) }
        if ($fits) { return [pscustomobject]@{ Result = $row.Result; Reason = $row.Reason; Message = '' } }
    }
    return [pscustomobject]@{ Result = 'FAIL'; Reason = ''; Message = "the stop text is not in the table of Get-StopReason: '$Text'" }
}

function Write-UnfinishedSteps {
    # Prints the STEP line of every step of -Steps that has none in -Ledger, after a run that stopped (ticket 6.1, AD-22; moved from the copies of
    # Write-MissingSteps, DW-452). The step -InProgress did not get what it waited for: FAIL. The other steps with no line get the result that goes with
    # -Reason (Get-StepReasonResult: COULD-NOT-RUN for a resource, NOT-APPLICABLE for no-content, needs-person or no-hardware:<kind>; ticket 6.23, DW-496);
    # with no -Reason they get FAIL, so this function never prints NOT-APPLICABLE or COULD-NOT-RUN with no reason. -InProgress '' names no step (a resource
    # that is missing). The reason not-selected comes from the parameters of the call, not from a stop: the caller prints that line, so it throws here.
    # It checks everything first: a step that is not valid, an -InProgress that is not in -Steps or a -Reason that is not on the list throws with the
    # prefix and prints nothing. The module reads no variable of the caller: -Steps and -Ledger are parameters.
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Steps,
        [Parameter(Mandatory)][AllowEmptyCollection()][System.Collections.Generic.HashSet[string]]$Ledger,
        [string]$InProgress = '',
        [string]$Reason = ''
    )
    $problems = New-Object System.Collections.Generic.List[string]
    if ($InProgress.Length -gt 0 -and $Steps -cnotcontains $InProgress) { $problems.Add("the step in progress '$InProgress' is not one of the steps ($($Steps -join ', '))") }
    # The result of the steps with no line: the one of the reason; a reason that is not on the list is checked below as COULD-NOT-RUN, for its message.
    $stepResult = Get-StepReasonResult -Reason $Reason
    if ($Reason -ceq 'not-selected') { $problems.Add("the reason 'not-selected' comes from the parameters of the call, so the caller prints that line, not a stop") }
    foreach ($step in $Steps) {
        $checkResult = if ($stepResult.Length -gt 0) { $stepResult } else { 'COULD-NOT-RUN' }
        foreach ($found in @(Get-StepFieldProblems -Id $step -Result $checkResult -Reason $Reason)) { if (-not $problems.Contains($found)) { $problems.Add($found) } }
    }
    if ($problems.Count -gt 0) { throw "Write-UnfinishedSteps: $($problems -join '; ')" }
    foreach ($step in $Steps) {
        if ($Ledger.Contains($step)) { continue }
        if ($step -ceq $InProgress -or $Reason.Length -eq 0) { Write-StepResult -Id $step -Result 'FAIL' -Ledger $Ledger }
        else { Write-StepResult -Id $step -Result $stepResult -Reason $Reason -Ledger $Ledger }
    }
}

# --- The step record and the cleanup frame (ticket backlog-47, DW-452, AD-22) ---
# One record of the steps of a run, in the module, in place of the copies in the checks: the results, the reasons, which steps began, ended and failed, the count of
# problems when each step began, and the step that is open. The result rule is one: a step is FAIL when the list of problems of the check grew between its start and its end;
# else it has the result the check gives (PASS by default). The module does not read a variable of the check: the list of problems comes in once, through New-StepRecord
# (a List of the check, read for .Count), as Set-CheckContext brings the rest. A check keeps its own names as aliases of the fields of the record
# (`$stepResults = $stepRecord.Results`), so the functions that print and judge the steps (Write-RunSteps and its kin) stay in the check and their STEP lines do not change.
# The module adds to that list only in two places: Write-StepResult (a bad or missing reason) and the cleanup frame.
# The cleanup frame runs the actions of a check in `finally`, each in its own try: an action that throws gives the problem 'cleanup: <text>' and the next one runs.
# With no handler of the check, the frame also writes the PROBLEM line of that problem (backlog-50, DW-564).

$script:StepRecord = $null

function Get-ModuleStepRecord {
    # The record of New-StepRecord; throws with the name of the caller when there is none.
    param([string]$Caller)
    if ($null -eq $script:StepRecord) { throw "${Caller}: no step record; call New-StepRecord first" }
    return $script:StepRecord
}

function New-StepRecord {
    # Makes the record of one run, keeps it as the record of this module and returns it. -Problems: the list of problems of the check (List[string] or List[object]).
    # The step functions read .Count; Write-StepResult and Invoke-RunCleanup also add a problem to it (Add-RecordProblem).
    # Fields: Problems; Results and Reasons (Dictionary[string,string], ordinal); Begun, Done and Failed (HashSet[string], ordinal); Marks ([ordered], id -> count of problems when the step began);
    # Open (the step that is open, '' for none) and At (the count of problems when it opened).
    param([Parameter(Mandatory)][AllowEmptyCollection()]$Problems)
    $ordinal = [System.StringComparer]::Ordinal
    $script:StepRecord = [pscustomobject]@{
        Problems = $Problems
        Results  = New-Object 'System.Collections.Generic.Dictionary[string,string]' $ordinal
        Reasons  = New-Object 'System.Collections.Generic.Dictionary[string,string]' $ordinal
        Begun    = New-Object 'System.Collections.Generic.HashSet[string]' $ordinal
        Done     = New-Object 'System.Collections.Generic.HashSet[string]' $ordinal
        Failed   = New-Object 'System.Collections.Generic.HashSet[string]' $ordinal
        Marks    = [ordered]@{}
        Open     = ''
        At       = 0
    }
    return $script:StepRecord
}

function Add-StepBegin {
    # The step began: it is in Begun, and Marks has the count of problems at this moment unless the step has a mark already. Open and At stay as they were
    # (steps that run one after the other and write their result later, and steps that interleave).
    param([Parameter(Mandatory)][string]$Id)
    $record = Get-ModuleStepRecord 'Add-StepBegin'
    [void]$record.Begun.Add($Id)
    if (-not $record.Marks.Contains($Id)) { $record.Marks[$Id] = [int]$record.Problems.Count }
}

function Start-StepPart {
    # A step or a part of a step opens: Add-StepBegin, and the step is the open one from the count of problems now.
    param([Parameter(Mandatory)][string]$Id)
    $record = Get-ModuleStepRecord 'Start-StepPart'
    Add-StepBegin -Id $Id
    $record.Open = $Id
    $record.At = [int]$record.Problems.Count
}

function Complete-StepPart {
    # The step or part ended: it is in Done, and in Failed when the list of problems grew since its base: -Since, else the count at the start of the open step
    # (when it is the open one), else the count now (no growth). The open step is closed.
    param([Parameter(Mandatory)][string]$Id, [int]$Since = -1)
    $record = Get-ModuleStepRecord 'Complete-StepPart'
    $base = if ($Since -ge 0) { $Since } elseif ($record.Open -ceq $Id) { $record.At } else { [int]$record.Problems.Count }
    if ($record.Problems.Count -gt $base) { [void]$record.Failed.Add($Id) }
    [void]$record.Done.Add($Id)
    if ($record.Open -ceq $Id) { $record.Open = '' }
}

function Add-StepFailure {
    # The step failed: it is in Failed. With -Since only when the list of problems grew since that count. An empty id changes nothing.
    param([string]$Id = '', [int]$Since = -1)
    $record = Get-ModuleStepRecord 'Add-StepFailure'
    if ($Id.Length -eq 0) { return }
    if ($Since -lt 0 -or $record.Problems.Count -gt $Since) { [void]$record.Failed.Add($Id) }
}

function Save-StepResult {
    # The result of a step that ended: the first rule that fits. 1: -Since and the list of problems grew since it: FAIL. 2: the step is in Failed: FAIL.
    # 3: -Result is not empty: that result as it is (and -Reason in Reasons when it is not empty). 4: -Found has an item: FAIL. 5: PASS.
    # Each save first drops the reason of the save before it: a reason belongs to the last result of the step (AD-22; backlog-50, DW-565).
    param([Parameter(Mandatory)][string]$Id, $Found = $null, [int]$Since = -1, [string]$Result = '', [string]$Reason = '')
    $record = Get-ModuleStepRecord 'Save-StepResult'
    [void]$record.Reasons.Remove($Id)
    $hasFound = $null -ne $Found -and @($Found).Count -gt 0
    if ($Since -ge 0 -and $record.Problems.Count -gt $Since) { $record.Results[$Id] = 'FAIL' }
    elseif ($record.Failed.Contains($Id)) { $record.Results[$Id] = 'FAIL' }
    elseif ($Result.Length -gt 0) {
        $record.Results[$Id] = $Result
        if ($Reason.Length -gt 0) { $record.Reasons[$Id] = $Reason }
    }
    elseif ($hasFound) { $record.Results[$Id] = 'FAIL' }
    else { $record.Results[$Id] = 'PASS' }
}

function Get-StepPartResult {
    # The result of a step that is open or has a mark: FAIL when the list of problems grew since the start of the step, else -Result (PASS by default).
    # A step that is not open and has no mark throws.
    param([Parameter(Mandatory)][string]$Id, [string]$Result = 'PASS')
    $record = Get-ModuleStepRecord 'Get-StepPartResult'
    $base = if ($record.Open -ceq $Id) { $record.At } elseif ($record.Marks.Contains($Id)) { [int]$record.Marks[$Id] } else { throw "Get-StepPartResult: the step '$Id' is not open and has no mark" }
    if ($record.Problems.Count -gt $base) { return 'FAIL' }
    return $Result
}

function Invoke-RunCleanup {
    # The cleanup of a run, for the `finally` of a check: each action in -Actions runs in order, each in its own try, so an action that throws does not skip the next ones. A thrown
    # action gives the problem 'cleanup: <text>' at once to -OnProblem (it gets the text as $Message and writes its own PROBLEM line), else to the list of problems of the record, in the
    # shape of that list and with a PROBLEM line, so a later action (the end of a step) sees it.
    # A handler that throws too does not stop the frame: the problem then goes to the record the same way, with no second entry when the list grew in the handler.
    # With neither a record nor a handler that works (nor a list of the record that takes it), the frame throws after all actions ran.
    # It calls no `exit` and returns nothing. The action runs in a child scope: it keeps a value for the code after it in a table or a list of the check, not in a variable it assigns.
    param([Parameter(Mandatory)][AllowEmptyCollection()][scriptblock[]]$Actions, [scriptblock]$OnProblem = $null)
    $unreported = New-Object System.Collections.Generic.List[string]
    foreach ($action in $Actions) {
        # The loop of one pass: a break or a continue in the action that is not in a loop of its own ends only this action (PowerShell looks for the loop up the call stack).
        try { do { $null = & $action } while ($false) }
        catch {
            $message = "cleanup: $($_.Exception.Message)"
            $record = $script:StepRecord
            $count = if ($null -ne $record) { [int]$record.Problems.Count } else { 0 }
            $handled = $false
            if ($null -ne $OnProblem) { try { & $OnProblem $message; $handled = $true } catch { } }
            if ($handled) { continue }
            if ($null -eq $record) { $unreported.Add($message); continue }
            try {
                if ($null -eq $OnProblem -or $record.Problems.Count -le $count) { Add-RecordProblem -List $record.Problems -Step 'cleanup' -Message $message }
                Write-ProblemLine -Message $message
            }
            catch { $unreported.Add($message) }
        }
    }
    if ($unreported.Count -gt 0) { throw "Invoke-RunCleanup: $($unreported -join '; ')" }
}

function Get-RunnerRefusal {
    # AD-21 (only through the script, ticket 6.13): '' when a live check may run, else 'not-under-runner'. The guard stops the mistake of an agent that starts a check by hand;
    # it does not stop a person (or a shell) that sets the variable to any pid or passes -Manual. It may run with -SelfTest (no action on the machine),
    # with -Manual (a person runs it by hand) or when MS_FOREGROUND_LOCK_OWNER holds a pid (tools/live-run.ps1 sets it for the checks it runs; the rule of the value is
    # Get-ForegroundLockEnvOwner). Whether that pid is alive does not matter. Both switches are parameters of the call: this function reads no variable of its caller.
    # The same rule is in runnerRefusal of tools/netflix-probe-common.mjs (one table, tools/fixtures/runner-refusal-cases.json).
    param([switch]$SelfTest, [switch]$Manual)
    if ($SelfTest -or $Manual) { return '' }
    if ((Get-ForegroundLockEnvOwner) -gt 0) { return '' }
    return 'not-under-runner'
}

function Test-UnderRunner {
    # The first statement of every live check after $Steps (ticket 6.13, AD-21): `if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }`.
    # $true: the check goes on, nothing is printed. $false: the check was refused; this function printed the STEP line of every step (COULD-NOT-RUN not-under-runner,
    # in the order of -Steps) and one VERDICT line, and the caller exits with 2. The module calls no `exit`.
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Steps,
        [switch]$SelfTest,
        [switch]$Manual
    )
    $reason = Get-RunnerRefusal -SelfTest:$SelfTest -Manual:$Manual
    if ($reason.Length -eq 0) { return $true }
    $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    Write-UnfinishedSteps -Steps $Steps -Ledger $ledger -Reason $reason
    Write-Host "VERDICT could not run: ${reason}: a live check runs only under tools/live-run.ps1 (MS_FOREGROUND_LOCK_OWNER is not set); a person passes -Manual (AD-21)"
    return $false
}

# --- The CASE line (AD-20, "Self-testy"): one line per case of a self-test or of a pure check. The format has this one home. ---
# `CASE PASS <case>`, `CASE FAIL <case>` or `CASE SKIP <case>: <reason>`, one space between the fields. A SKIP always has a reason;
# a PASS or a FAIL has none. The reason has no colon, so a reader splits a SKIP line at its last ': ' even when the case has one.
# The detail of a failure (-Detail, FAIL only) goes in the lines under the CASE line, each with 4 spaces in front; it never goes in the CASE line.

function Get-CaseFieldProblems {
    # The problems of the fields of one CASE line; an empty list when they are valid. Write-CaseResult throws on any of them.
    param([string]$Name, [string]$Result, [string]$Reason, [string]$Detail)
    $problems = New-Object System.Collections.Generic.List[string]
    # \z, not $: a `$` anchor also matches before a final line feed, and a field with one would print two lines.
    if ($Name -cnotmatch '^\S(?:[^\r\n]*\S)?\z') { $problems.Add("the case name '$($Name -replace "`r", '\r' -replace "`n", '\n')' is empty, has white space at its start or end, or has a line break") }
    # Case-sensitive on purpose: a ValidateSet attribute is not, and it would also throw without the prefix of this function.
    if (@('PASS', 'FAIL', 'SKIP') -cnotcontains $Result) { $problems.Add("the result '$Result' is not one of PASS, FAIL, SKIP") }
    elseif ($Result -ceq 'SKIP') {
        if ($Reason.Trim().Length -eq 0) { $problems.Add('the result SKIP needs a reason') }
        elseif ($Reason -cnotmatch '^[^:\s](?:[^:\r\n]*[^:\s])?\z') { $problems.Add("the reason '$($Reason -replace "`r", '\r' -replace "`n", '\n')' has a colon, a line break, or white space at its start or end") }
    }
    elseif ($Reason.Length -gt 0) { $problems.Add("the result $Result takes no reason, got '$Reason'") }
    if ($Detail.Length -gt 0 -and $Result -cne 'FAIL') { $problems.Add("the result '$Result' takes no detail (FAIL only)") }
    return $problems.ToArray()
}

function Write-CaseResult {
    # Prints one CASE line (and the detail lines of a FAIL). A field that is not valid throws and prints nothing.
    # -Ledger (a HashSet[string] of the script, ordinal) makes a second line for the same -Name throw, so a script cannot print one case twice.
    param(
        [string]$Name = '',
        [string]$Result = '',
        [string]$Reason = '',
        [string]$Detail = '',
        [System.Collections.Generic.HashSet[string]]$Ledger = $null
    )
    $problems = @(Get-CaseFieldProblems -Name $Name -Result $Result -Reason $Reason -Detail $Detail)
    if ($problems.Count -gt 0) { throw "Write-CaseResult: $($problems -join '; ')" }
    if ($null -ne $Ledger -and -not $Ledger.Add($Name)) { throw "Write-CaseResult: the case '$Name' has a CASE line already" }
    if ($Result -ceq 'SKIP') { Write-Host "CASE SKIP ${Name}: $Reason" } else { Write-Host "CASE $Result $Name" }
    $detailText = $Detail.TrimEnd("`r", "`n")
    if ($detailText.Length -gt 0) { foreach ($line in ($detailText -split "\r\n|\r|\n")) { Write-Host ('    ' + $line) } }
}

function Read-CheckLog {
    # Every entry of the check's own data root, in order (the files are shared for reading: the app keeps its log open). -Folder is its `logs` folder.
    # Moved from check-supervise.ps1 and check-hotfix-driver.ps1 (ticket 11.19).
    param([string]$Folder)
    $entries = New-Object System.Collections.Generic.List[object]
    if (-not (Test-Path -LiteralPath $Folder -PathType Container)) { return @() }
    foreach ($file in @(Get-ChildItem -LiteralPath $Folder -Filter 'mediastation-*.jsonl' | Sort-Object Name)) {
        $stream = [System.IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite')
        try { $text = (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
        foreach ($line in ($text -split "`n")) {
            if ($line.Trim().Length -eq 0) { continue }
            try { $entries.Add(($line | ConvertFrom-Json)) } catch { }
        }
    }
    return $entries.ToArray()
}

function Save-RunLog {
    # The raw lines of one run (through its own `stop`, see Get-RunEntries -ThroughOtherStarts) as run-<Name>.jsonl in -EvidenceDir, UTF-8 without BOM.
    # Moved from check-smoke.ps1 (Save-RunLog) and check-update.ps1 (Save-Slice) (ticket 11.19).
    param([string]$Name, [int]$ProcessId, [string]$EvidenceDir)
    [System.IO.File]::WriteAllLines((Join-Path $EvidenceDir "run-$Name.jsonl"), [string[]]@(Get-RunEntries -ProcessId $ProcessId -ThroughOtherStarts -Raw), $script:Utf8)
}

function Start-TestTask {
    # Starts the scheduled task of the check by name.
    # Moved from check-install.ps1 and check-supervise.ps1 (ticket 11.19).
    param([string]$TaskName)
    Note "Start-ScheduledTask $TaskName"
    Start-ScheduledTask -TaskName $TaskName
}

Export-ModuleMember -Function ConvertTo-UtcOffset, ConvertTo-Entries, Test-PathUnderFolder, Get-PreflightReason, Get-FolderHash, Invoke-ToolScript, Get-ProcessesUnder, Stop-ProcessesUnder, Get-MediaStationProcessesUnder, Find-SupervisorPair, Get-ParentageProblems, Get-TaskFacts, Get-TaskProblems, Get-SupervisorPidSince, Write-CheckConfig, Get-InstallJsonProblems, Get-UserLogStartProblems, Copy-NetflixProfile, Get-StartPids, Set-CheckContext, Note, Wait-For, Get-RunEntries, Add-Jsonl, Send-Key, Set-Front, Stop-Profile, Get-ProfileProcesses, Save-Evidence, Wait-ForegroundLock, Get-ForegroundLockState, Get-ForegroundLockEnvOwner, Set-ForegroundLockEnvOwner, Test-LockOwnerAlive, Set-ChecksPSModulePath, Get-OskReplayText, Get-OskShowLeaks, Get-ShellAfterOskClose, Get-ShellAfterBackBudgetMs, Read-ForegroundSettleMs, Resolve-CursorLanding, Get-MaxClipInset, Test-ClipInsetOfWindow, Get-MoonlightClientPath, Get-NotepadProcessCount, Get-WindowTitleText, Test-PopupHostClass, Wait-WindowTitle, Get-ManagedShellHandle, Send-ShellTileKey, Send-AppMenuKey, Get-RunEntriesSince, Test-FailedStateEntry, Get-SlowPageOrigin, Write-SlowPageDriver, Get-CheckBrowserArguments, Start-CheckBrowser, Get-FetchPausedAction, Start-FetchInterceptor, Stop-FetchInterceptor, Read-FetchHolds, Get-FetchHoldProblems, Get-TrustSnapshot, Get-TrustProblems, Get-DropEntryProblems, Get-AdoptionWindowProblems, Test-TcpPortListening, Get-UserCdpPorts, Test-TcpPort, Get-WindowClass, Read-StandInEvents, Get-UnexpectedLogProblems, Get-Mark, Get-Since, Get-FileState, Get-LastRule, New-Found, Get-CheckEdgeExe, Select-CdpPageTarget, Select-SinglePageTarget, Select-PageTargets, Get-CheckChildEnvironment, Start-CheckChildProcess, Get-FreePort, Complete-Step, Write-StepResult, Get-StepReasonResult, Get-StepLineProblems, Get-StopReason, Write-UnfinishedSteps, New-StepRecord, Add-StepBegin, Start-StepPart, Complete-StepPart, Add-StepFailure, Save-StepResult, Get-StepPartResult, Invoke-RunCleanup, Get-RunnerRefusal, Test-UnderRunner, Write-CaseResult, Read-CheckLog, Save-RunLog, Start-TestTask, Read-IdleMachineConfig, Get-IdleFacts, Get-IdleVerdict
