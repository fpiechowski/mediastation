<#
.SYNOPSIS
    Story 7.16 check (AD-15, DW-60, DW-61): the Orchestrator sees the real foreground window from the start of the app, after a
    silent first raise and after Alt+Tab, live on this machine.

.DESCRIPTION
    Windows PowerShell, no elevation, no change in `config`, no tile and no CDP port. The harness has to stay off: a run that
    logs `devHarnessEnabled` fails. While `foreground.lock` of the pause measurement names a live process the script waits,
    because the check needs the foreground; a MediaStation that is still running after that gives code 2.

    A witness (`SetWinEventHook` on its own thread with a message pump) counts `EVENT_SYSTEM_FOREGROUND` independently of the
    app. A step without an event for the window that came on top, whose entry came from the probe (`foregroundProbeDetected`),
    is a silent step. The probe corrects a dead hook within 500 ms, so the last entry alone cannot show one: a run in which
    every step with a witness event also needed the probe is a failure. A silent first raise needs a window
    shown while its thread is in the background, so the window on top belongs to another process: a child PowerShell with a
    `Form`. With it on top this script has no foreground right to pass on, so the app's shell and the second helper (a `Form`
    on a thread of this script, with a pump) start in the background.

      1. Starts: `-Starts` runs of the app started through `Win32_Process.Create`, with the foreign window on top, so the
         shell stays behind it. Each has a `foregroundChanged` entry within 5 s. After 1.5 s the entries pass
         `Test-ForegroundStep` against `GetForegroundWindow`, with its owner: a run in which the shell still won the foreground
         is evaluated against the shell, not failed. `CloseMainWindow` ends each run with code 0.
      2. Raises: one instance, `-Raises` raises with `SetForegroundWindow` after an Alt tap: the shell, the new second window,
         the foreign window, and again in that order. After 1.5 s the last entry of the step names `GetForegroundWindow`,
         and the shell has `owner: shell`.
      3. Alt+Tab: `-AltTabs` real switches through the system switcher (`keybd_event`). Same evaluation, and the app has to
         log the target, not the switcher. Each one has to land on the other of the two windows on top.

    A step that does not reach its target is code 2, not a failure of the code. The evaluations are the pure functions
    `Test-ForegroundStep` and `Test-HookReported`; `-SelfTest` runs them on tables without windows.

    Warnings and errors of the run other than `appIconMissing` are failures. Evidence (`measurements.jsonl`, a screenshot) goes
    to `logs\foreground-report-evidence-<ts>`. Exit code: 0 = PASS, 1 = FAIL, 2 = could not run, or no raise of the shell was
    silent, so the first silent raise of the shell has no evidence in this run.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-foreground-report.ps1
#>
param(
    [string]$MediaStation = '',
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [ValidateRange(1, 50)][int]$Starts = 5,
    [ValidateRange(1, 50)][int]$Raises = 5,
    [ValidateRange(1, 50)][int]$AltTabs = 4,
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240,
    [string]$EvidenceDir = '',
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'

function Test-ForegroundStep {
    # One step: the foreground at its end, its foregroundChanged entries in log order (hwnd, owner), the witness events and
    # the probe entries for that window. Once the app has named the target no other window may follow: with the probe a late
    # event of the switcher would still end on the target, 500 ms late.
    param([long]$Foreground, [object[]]$Entries = @(), [int]$WitnessCount = 0, [int]$ProbeCount = 0, [string]$ExpectedOwner = '')
    $reason = ''
    $hwnds = @($Entries | ForEach-Object { [long]$_.hwnd })
    if ($hwnds.Count -eq 0) {
        $reason = "no foregroundChanged entry, foreground $Foreground"
    }
    elseif ($hwnds[-1] -ne $Foreground) {
        $reason = "last entry names $($hwnds[-1]), foreground $Foreground"
    }
    else {
        $seen = $false
        foreach ($hwnd in $hwnds) {
            if ($hwnd -eq $Foreground) { $seen = $true }
            elseif ($seen) { $reason = "entry for $hwnd after the entry for the foreground $Foreground"; break }
        }
        if ($reason.Length -eq 0 -and $ExpectedOwner.Length -gt 0 -and [string]$Entries[-1].owner -ne $ExpectedOwner) {
            $reason = "owner $($Entries[-1].owner), expected $ExpectedOwner"
        }
    }
    $pass = $reason.Length -eq 0
    return [pscustomobject]@{ Pass = $pass; Silent = ($pass -and $WitnessCount -eq 0 -and $ProbeCount -gt 0); Reason = $reason }
}

function Test-HookReported {
    # Steps with a witness event, and how many of them also needed the probe. All of them means the hook reports nothing;
    # a single one is a tick that beat the event.
    param([int]$EventSteps, [int]$FromProbe)
    return ($EventSteps -eq 0 -or $FromProbe -lt $EventSteps)
}

if ($SelfTest) {
    $target = 100; $switcher = 200
    $cases = @(
        @{ Name = 'matching'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = 'foreign'; Pass = $true; Silent = $false },
        @{ Name = 'repeated'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }, @{ hwnd = $target; owner = 'foreign' }); Witness = 2; Owner = ''; Pass = $true; Silent = $false },
        @{ Name = 'switcher then target'; Foreground = $target; Entries = @(@{ hwnd = $switcher; owner = 'foreign' }, @{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = ''; Pass = $true; Silent = $false },
        @{ Name = 'late switcher'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }, @{ hwnd = $switcher; owner = 'foreign' }); Witness = 1; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'late switcher corrected by the probe'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }, @{ hwnd = $switcher; owner = 'foreign' }, @{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'no entry'; Foreground = $target; Entries = @(); Witness = 1; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'silent with an entry'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'shell' }); Witness = 0; Probe = 1; Owner = 'shell'; Pass = $true; Silent = $true },
        @{ Name = 'witness missed the event the hook reported'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'shell' }); Witness = 0; Probe = 0; Owner = 'shell'; Pass = $true; Silent = $false },
        @{ Name = 'silent without an entry'; Foreground = $target; Entries = @(); Witness = 0; Owner = ''; Pass = $false; Silent = $false },
        @{ Name = 'wrong owner'; Foreground = $target; Entries = @(@{ hwnd = $target; owner = 'foreign' }); Witness = 1; Owner = 'shell'; Pass = $false; Silent = $false }
    )
    $failed = 0
    foreach ($case in $cases) {
        $result = Test-ForegroundStep -Foreground $case.Foreground -Entries $case.Entries -WitnessCount $case.Witness -ProbeCount $case.Probe -ExpectedOwner $case.Owner
        $ok = $result.Pass -eq $case.Pass -and $result.Silent -eq $case.Silent
        if (-not $ok) { $failed++ }
        Write-Host ('{0} {1}: pass {2}, silent {3} {4}' -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $case.Name, $result.Pass, $result.Silent, $result.Reason)
    }
    $hookCases = @(
        @{ Name = 'hook reports every event'; EventSteps = 7; FromProbe = 0; Pass = $true },
        @{ Name = 'a tick beat one event'; EventSteps = 7; FromProbe = 1; Pass = $true },
        @{ Name = 'dead hook, the probe reports everything'; EventSteps = 7; FromProbe = 7; Pass = $false },
        @{ Name = 'no step with an event'; EventSteps = 0; FromProbe = 0; Pass = $true }
    )
    foreach ($case in $hookCases) {
        $pass = Test-HookReported -EventSteps $case.EventSteps -FromProbe $case.FromProbe
        $ok = $pass -eq $case.Pass
        if (-not $ok) { $failed++ }
        Write-Host ('{0} {1}: pass {2}' -f $(if ($ok) { 'ok  ' } else { 'FAIL' }), $case.Name, $pass)
    }
    if ($failed -gt 0) { Write-Host "VERDICT FAIL: $failed self-test cases" -ForegroundColor Red; exit 1 }
    Write-Host ('VERDICT PASS: {0} self-test cases' -f ($cases.Count + $hookCases.Count)) -ForegroundColor Green
    exit 0
}

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($MediaStation)) {
    $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
    if (-not (Test-Path -LiteralPath $MediaStation)) {
        $MediaStation = Join-Path $repoRoot 'src\MediaStation.App\bin\Release\net10.0-windows\MediaStation.exe'
    }
}

if (-not ('ForegroundReport.Native' -as [type])) {
    Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ForegroundReport
{
    public static class Native
    {
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int size);

        public static string ClassOf(long hwnd)
        {
            var name = new StringBuilder(256);
            return GetClassName(new IntPtr(hwnd), name, name.Capacity) > 0 ? name.ToString() : "";
        }
    }

    /// <summary>EVENT_SYSTEM_FOREGROUND in this process, independent of the app. The callback goes through the pump of its thread.</summary>
    public sealed class Witness : IDisposable
    {
        private const uint EventSystemForeground = 3;
        private const uint WinEventOutOfContext = 0;
        private const uint WmQuit = 0x0012;

        private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [StructLayout(LayoutKind.Sequential)]
        private struct Msg
        {
            public IntPtr Hwnd;
            public uint Message;
            public UIntPtr WParam;
            public IntPtr LParam;
            public uint Time;
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern int GetMessage(out Msg message, IntPtr hwnd, uint min, uint max);
        [DllImport("user32.dll")] private static extern bool PostThreadMessage(uint thread, uint message, UIntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool PeekMessage(out Msg message, IntPtr hwnd, uint min, uint max, uint remove);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

        private readonly List<long> _events = new List<long>();
        private readonly ManualResetEvent _ready = new ManualResetEvent(false);
        private readonly WinEventProc _proc;
        private readonly Thread _thread;
        private uint _threadId;
        private bool _hooked;

        public Witness()
        {
            _proc = OnEvent;
            _thread = new Thread(Run);
            _thread.IsBackground = true;
            _thread.Start();
            if (!_ready.WaitOne(10000) || !_hooked) { throw new InvalidOperationException("The witness hook did not start."); }
        }

        public int Count { get { lock (_events) { return _events.Count; } } }

        public long[] Since(int mark)
        {
            lock (_events) { return _events.GetRange(mark, _events.Count - mark).ToArray(); }
        }

        public void Dispose()
        {
            PostThreadMessage(_threadId, WmQuit, UIntPtr.Zero, IntPtr.Zero);
            _thread.Join(5000);
        }

        private void OnEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            lock (_events) { _events.Add(hwnd.ToInt64()); }
        }

        private void Run()
        {
            Msg message;
            _threadId = GetCurrentThreadId();
            PeekMessage(out message, IntPtr.Zero, 0, 0, 0);
            var hook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _proc, 0, 0, WinEventOutOfContext);
            _hooked = hook != IntPtr.Zero;
            _ready.Set();
            while (GetMessage(out message, IntPtr.Zero, 0, 0) > 0) { }
            if (_hooked) { UnhookWinEvent(hook); }
        }
    }

    /// <summary>A plain window on its own thread with a pump. Shown while another process has the foreground, it stays behind it.</summary>
    public sealed class HelperWindow : IDisposable
    {
        private readonly ManualResetEvent _ready = new ManualResetEvent(false);
        private readonly Thread _thread;
        private readonly string _title;
        private readonly int _left;
        private Form _form;

        public HelperWindow(string title, int left)
        {
            _title = title;
            _left = left;
            _thread = new Thread(Run);
            _thread.IsBackground = true;
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            if (!_ready.WaitOne(10000)) { throw new InvalidOperationException("The helper window did not appear."); }
        }

        public long Handle { get; private set; }

        public void Dispose()
        {
            try { _form.BeginInvoke(new MethodInvoker(_form.Close)); } catch (InvalidOperationException) { }
            _thread.Join(5000);
        }

        private void Run()
        {
            _form = new Form();
            _form.Text = _title;
            _form.StartPosition = FormStartPosition.Manual;
            _form.Location = new Point(_left, 40);
            _form.Size = new Size(320, 200);
            _form.Shown += delegate { Handle = _form.Handle.ToInt64(); _ready.Set(); };
            Application.Run(_form);
        }
    }
}
'@
}

$native = [ForegroundReport.Native]
# Physical pixels: without DPI awareness a scaled TV output gives logical metrics and the screenshot shows only a corner.
[void]$native::SetProcessDPIAware()
$SW_RESTORE = 9
$VK_MENU = 0x12
$VK_TAB = 0x09
$KEYEVENTF_KEYUP = 2
$problems = New-Object System.Collections.Generic.List[string]
$allowed = @('appIconMissing')
$couldNotRun = ''
$evidenceDir = if ([string]::IsNullOrWhiteSpace($EvidenceDir)) { Join-Path $LogsDir ('foreground-report-evidence-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')) } else { $EvidenceDir }
$evidenceJsonl = Join-Path $evidenceDir 'measurements.jsonl'
$lockPath = Join-Path $env:LOCALAPPDATA 'MediaStation\pause-measure\foreground.lock'
$utf8 = New-Object System.Text.UTF8Encoding $false

function Stop-CouldNotRun { param([string]$Reason) Write-Host "VERDICT could not run: $Reason"; exit 2 }

function Add-Jsonl {
    param([object]$Record)
    [System.IO.File]::AppendAllText($evidenceJsonl, ($Record | ConvertTo-Json -Compress -Depth 8) + "`n", $utf8)
}

function Note { param([string]$Message) Write-Host ('{0} {1}' -f [DateTimeOffset]::UtcNow.ToString('HH:mm:ss.fff'), $Message) }

function Problem { param([string]$Message) $problems.Add($Message); Note "  PROBLEM: $Message" }

function Abort-CouldNotRun {
    # Inside the run: the cleanup in `finally` still has to happen, so the verdict comes at the end of the script.
    param([string]$Reason)
    $script:couldNotRun = $Reason
    throw "could not run: $Reason"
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

function Get-ForegroundHwnd { return $native::GetForegroundWindow().ToInt64() }

function Set-Front {
    param([long]$Hwnd)
    $handle = [IntPtr]$Hwnd
    if ($native::IsIconic($handle)) { [void]$native::ShowWindow($handle, $SW_RESTORE) }
    if ((Get-ForegroundHwnd) -eq $Hwnd) { return }
    $native::keybd_event($VK_MENU, 0, 0, [UIntPtr]::Zero)
    $native::keybd_event($VK_MENU, 0, $KEYEVENTF_KEYUP, [UIntPtr]::Zero)
    [void]$native::SetForegroundWindow($handle)
}

function Send-AltTab {
    # Through the real system switcher: Alt held over Tab, then released.
    $native::keybd_event($VK_MENU, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 100
    $native::keybd_event($VK_TAB, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    $native::keybd_event($VK_TAB, 0, $KEYEVENTF_KEYUP, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 150
    $native::keybd_event($VK_MENU, 0, $KEYEVENTF_KEYUP, [UIntPtr]::Zero)
}

function Save-Screenshot {
    param([string]$Stage)
    $png = Join-Path $evidenceDir ('{0}.png' -f $Stage)
    try {
        $left = $native::GetSystemMetrics(76); $top = $native::GetSystemMetrics(77)
        $width = $native::GetSystemMetrics(78); $height = $native::GetSystemMetrics(79)
        $bitmap = New-Object System.Drawing.Bitmap($width, $height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($left, $top, 0, 0, [System.Drawing.Size]::new($width, $height))
        $bitmap.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        $graphics.Dispose(); $bitmap.Dispose()
        Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; screenshot = $png; foreground = (Get-ForegroundHwnd) })
    } catch { Problem "${Stage}: screenshot failed: $($_.Exception.Message)" }
}

function Start-App {
    # In the background: this script's own Alt taps give what it starts the foreground right, so the shell would win the
    # foreground at its start. Started by WMI it has no such right, stays behind the foreign window, and its first raise
    # is the silent case of DW-61.
    $created = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = '"' + $MediaStation + '"'; CurrentDirectory = (Split-Path -Parent $MediaStation) }
    if ($created.ReturnValue -ne 0) { throw "Win32_Process.Create returned $($created.ReturnValue)" }
    $started = Get-Process -Id ([int]$created.ProcessId)
    # The handle has to be taken while the process lives, or ExitCode stays empty after it exits.
    [void]$started.Handle
    Note ("MediaStation pid {0}" -f $started.Id)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-start'; pid = $started.Id })
    return $started
}

function Stop-App {
    # Closes the app, then checks the exit code and the levels of the whole run.
    param($App)
    if (-not (Wait-For -Seconds 30 -Condition { $App.Refresh(); $App.HasExited -or $App.MainWindowHandle -ne 0 })) { Problem "pid $($App.Id): no main window to close" }
    $entries = $null
    if (-not $App.HasExited) { [void]$App.CloseMainWindow() }
    if (-not $App.WaitForExit(15000)) {
        Problem "pid $($App.Id): did not exit within 15 s"
        Stop-Process -Id $App.Id -Force -ErrorAction SilentlyContinue
        [void]$App.WaitForExit(5000)
    }
    elseif ($App.ExitCode -ne 0) { Problem "pid $($App.Id): exit code $($App.ExitCode)" }
    $entries = @(Get-RunEntries -ProcessId $App.Id)
    if (@($entries | Where-Object { $_.msg -eq 'devHarnessEnabled' }).Count -ne 0) { Problem "pid $($App.Id): the dev harness is enabled" }
    foreach ($entry in @($entries | Where-Object { $_.level -in @('warn', 'error') -and $allowed -notcontains $_.msg })) {
        Problem ("pid {0}: unexpected log {1}: {2} {3}" -f $App.Id, $entry.level, $entry.msg, ($entry.data | ConvertTo-Json -Compress -Depth 4))
    }
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'mediastation-stop'; pid = $App.Id; exitCode = $App.ExitCode })
}

function Start-ForeignWindow {
    # A window of another process: while it is on top, this script cannot pass the foreground right to what it starts.
    # No console and no show flags, because the first ShowWindow of a process obeys STARTUPINFO.
    $handleFile = Join-Path $evidenceDir 'foreign-window.txt'
    $code = @"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
`$form = New-Object System.Windows.Forms.Form
`$form.Text = 'Foreground check foreign'
`$form.StartPosition = 'Manual'
`$form.Location = New-Object System.Drawing.Point(60, 40)
`$form.Size = New-Object System.Drawing.Size(320, 200)
`$form.Add_Shown({ [System.IO.File]::WriteAllText('$handleFile', `$form.Handle.ToInt64().ToString()) })
[System.Windows.Forms.Application]::Run(`$form)
"@
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = 'powershell.exe'
    $info.Arguments = '-NoProfile -NonInteractive -EncodedCommand ' + [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($code))
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    # A stale file from a reused -EvidenceDir would name a dead window, and a file just created can still be empty.
    Remove-Item -LiteralPath $handleFile -Force -ErrorAction SilentlyContinue
    $script:foreignProcess = [System.Diagnostics.Process]::Start($info)
    if (-not (Wait-For -Seconds 30 -Condition { (Read-WindowHandle -Path $handleFile) -gt 0 })) { throw 'The foreign window did not appear within 30s.' }
    return (Read-WindowHandle -Path $handleFile)
}

function Read-WindowHandle {
    # The hwnd in the file, or 0 while the file is missing, locked, empty or not a number.
    param([string]$Path)
    $value = [long]0
    try { [void][long]::TryParse(([string](Get-Content -LiteralPath $Path -Raw -ErrorAction Stop)).Trim(), [ref]$value) } catch { return [long]0 }
    return $value
}

function Show-ForeignOnTop {
    param([long]$Hwnd, [string]$Stage)
    Set-Front -Hwnd $Hwnd
    if (-not (Wait-For -Seconds 3 -Condition { (Get-ForegroundHwnd) -eq $Hwnd })) { Abort-CouldNotRun "${Stage}: the foreign window did not come on top: $(Get-ForegroundHwnd)" }
    # Before a start, so that the Alt tap and the raise are not the newest input of this process.
    Start-Sleep -Milliseconds 300
}

function Get-StepEntries {
    param($App, [int]$Mark, [string]$Msg = 'foregroundChanged')
    return @(Get-RunEntries -ProcessId $App.Id -Msg $Msg | Select-Object -Skip $Mark | ForEach-Object { $_.data })
}

function Assert-StartupReport {
    # The startup report has to name the window on top, as no event says so (DW-60). A start in which the shell still won the
    # foreground is not a failure of the code, so the entries are compared with the real foreground. Returns the shell's hwnd.
    param($App, [string]$Label, [long]$Foreign)
    $managed = @(Get-RunEntries -ProcessId $App.Id -Msg 'managedShell') | Select-Object -Last 1
    if ($null -eq $managed) { throw "${Label}: no managedShell entry" }
    $shell = [long]$managed.data.hwnd
    $foreground = Get-ForegroundHwnd
    $entries = @(Get-StepEntries -App $App -Mark 0)
    $result = Test-ForegroundStep -Foreground $foreground -Entries $entries -WitnessCount 0 -ExpectedOwner $(if ($foreground -eq $shell) { 'shell' } else { 'foreign' })
    Note ("{0}: foreground {1} ({2}), entries [{3}], pass {4}" -f $Label, $foreground, $native::ClassOf($foreground), (@($entries | ForEach-Object { '{0}:{1}' -f $_.hwnd, $_.owner }) -join ', '), $result.Pass)
    Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'start'; label = $Label; pid = $App.Id; foreground = $foreground; foregroundClass = $native::ClassOf($foreground); foreign = $Foreign; shell = $shell; entries = @($entries | ForEach-Object { [ordered]@{ hwnd = $_.hwnd; pid = $_.pid; owner = $_.owner } }); pass = $result.Pass; reason = $result.Reason })
    if (-not $result.Pass) { Problem "${Label}: $($result.Reason)" }
    return $shell
}

function Invoke-Step {
    # One raise or switch and its evaluation after 1.5 s.
    param($App, [string]$Stage, [int]$Index, [long]$Shell, [long]$Expected, [scriptblock]$Act)
    $before = Get-ForegroundHwnd
    $mark = @(Get-RunEntries -ProcessId $App.Id -Msg 'foregroundChanged').Count
    $probeMark = @(Get-RunEntries -ProcessId $App.Id -Msg 'foregroundProbeDetected').Count
    $witnessMark = $witness.Count
    & $Act
    Start-Sleep -Milliseconds 1500
    $foreground = Get-ForegroundHwnd
    if ($foreground -eq $before) { Abort-CouldNotRun "${Stage} ${Index}: the foreground stayed on $before ($($native::ClassOf($before)))" }
    if ($foreground -ne $Expected) { Abort-CouldNotRun "${Stage} ${Index}: the foreground is $foreground ($($native::ClassOf($foreground))), expected $Expected" }

    $entries = @(Get-StepEntries -App $App -Mark $mark)
    $events = @($witness.Since($witnessMark))
    $forTarget = @($events | Where-Object { $_ -eq $foreground }).Count
    $probesForTarget = @(Get-StepEntries -App $App -Mark $probeMark -Msg 'foregroundProbeDetected' | Where-Object { [long]$_.hwnd -eq $foreground }).Count
    $owner = if ($foreground -eq $Shell) { 'shell' } else { 'foreign' }
    $result = Test-ForegroundStep -Foreground $foreground -Entries $entries -WitnessCount $forTarget -ProbeCount $probesForTarget -ExpectedOwner $owner
    $lateEvent = $events.Count -gt 0 -and $events[-1] -ne $foreground
    Note ("{0} {1}: foreground {2} ({3}), entries [{4}], witness {5}/{6}, probe {7}, silent {8}, late last event {9}, pass {10}" -f $Stage, $Index, $foreground, $native::ClassOf($foreground), (@($entries | ForEach-Object { $_.hwnd }) -join ', '), $forTarget, $events.Count, $probesForTarget, $result.Silent, $lateEvent, $result.Pass)
    Add-Jsonl -Record ([ordered]@{
            utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = $Stage; index = $Index; before = $before; foreground = $foreground; foregroundClass = $native::ClassOf($foreground)
            entries = @($entries | ForEach-Object { [ordered]@{ hwnd = $_.hwnd; pid = $_.pid; owner = $_.owner } })
            witness = @($events | ForEach-Object { [ordered]@{ hwnd = $_; class = $native::ClassOf($_) } })
            witnessForTarget = $forTarget; probesForTarget = $probesForTarget; silent = $result.Silent; lateLastEvent = $lateEvent; pass = $result.Pass; reason = $result.Reason
        })
    if (-not $result.Pass) { Problem "${Stage} ${Index}: $($result.Reason)" }
    if ($result.Silent) { $script:silentSteps++ }
    if ($result.Silent -and $foreground -eq $Shell) { $script:silentShellSteps++ }
    if ($lateEvent) { $script:lateSteps++ }
    if ($forTarget -gt 0) {
        $script:eventSteps++
        if ($probesForTarget -gt 0) { $script:eventStepsFromProbe++ }
    }
}

# --- Preflight. ---
if (-not (Test-Path -LiteralPath $MediaStation)) { Stop-CouldNotRun "MediaStation.exe not found: $MediaStation - build or publish Release first." }
Wait-ForegroundLock
if (@(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue).Count -gt 0) { Stop-CouldNotRun 'MediaStation is already running; close it and retry' }

[void](New-Item -ItemType Directory -Path $evidenceDir -Force)
$machine = [ordered]@{ computer = $env:COMPUTERNAME; board = (Get-CimInstance Win32_BaseBoard).Product; model = (Get-CimInstance Win32_ComputerSystem).Model; mediaStation = $MediaStation }
Note ('machine ' + ($machine | ConvertTo-Json -Compress))
Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'machine'; machine = $machine })

$app = $null
$witness = $null
$foreignProcess = $null
$secondHelper = $null
$silentSteps = 0
$silentShellSteps = 0
$lateSteps = 0
$eventSteps = 0
$eventStepsFromProbe = 0
try {
    $witness = New-Object ForegroundReport.Witness
    $foreignHwnd = Start-ForeignWindow

    # 1. Starts.
    Note '=== 1. starts ==='
    for ($run = 1; $run -le $Starts; $run++) {
        Show-ForeignOnTop -Hwnd $foreignHwnd -Stage "start $run"
        $app = Start-App
        if (Wait-For -Seconds 5 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'foregroundChanged').Count -ge 1 }) {
            Start-Sleep -Milliseconds 1500
            [void](Assert-StartupReport -App $app -Label "start $run" -Foreign $foreignHwnd)
        }
        else { Problem "start ${run}: no foregroundChanged within 5 s" }
        Stop-App -App $app
        $app = $null
    }

    # 2. Raises.
    Note '=== 2. raises ==='
    Show-ForeignOnTop -Hwnd $foreignHwnd -Stage 'raises'
    $app = Start-App
    if (-not (Wait-For -Seconds 30 -Condition { @(Get-RunEntries -ProcessId $app.Id -Msg 'snapshotPublished').Count -ge 1 })) { throw 'No snapshotPublished within 30s.' }
    Start-Sleep -Seconds 2
    $shellHwnd = Assert-StartupReport -App $app -Label 'raises start' -Foreign $foreignHwnd

    # Created now, behind the foreign window, so its first raise repeats the silent case of the shell.
    $secondHelper = New-Object ForegroundReport.HelperWindow('Foreground check 2', 400)
    Start-Sleep -Milliseconds 300
    $sequence = @($shellHwnd, $secondHelper.Handle, $foreignHwnd)
    for ($step = 0; $step -lt $Raises; $step++) {
        $target = $sequence[$step % $sequence.Count]
        # The shell can win the foreground at its start; a raise of the window on top would not be a raise.
        if ((Get-ForegroundHwnd) -eq $target) { $target = $sequence[($step + 1) % $sequence.Count] }
        Invoke-Step -App $app -Stage 'raise' -Index ($step + 1) -Shell $shellHwnd -Expected $target -Act { Set-Front -Hwnd $target }
    }

    # 3. Alt+Tab: the shell and the foreign window are the two windows on top, so each switch goes between them.
    Note '=== 3. Alt+Tab ==='
    Set-Front -Hwnd $shellHwnd
    Start-Sleep -Milliseconds 500
    Set-Front -Hwnd $foreignHwnd
    Start-Sleep -Milliseconds 500
    for ($step = 1; $step -le $AltTabs; $step++) {
        $target = if ((Get-ForegroundHwnd) -eq $shellHwnd) { $foreignHwnd } else { $shellHwnd }
        Invoke-Step -App $app -Stage 'alt-tab' -Index $step -Shell $shellHwnd -Expected $target -Act { Send-AltTab }
    }
    if (-not (Test-HookReported -EventSteps $eventSteps -FromProbe $eventStepsFromProbe)) { Problem "all $eventSteps steps with a witness event needed the probe: the hook reports nothing" }
    Save-Screenshot -Stage 'after-alt-tab'
    Stop-App -App $app
    $app = $null
}
catch {
    if ($couldNotRun.Length -eq 0) { $problems.Add('run aborted: ' + $_.Exception.Message) }
}
finally {
    try {
        if ($null -ne $app -and -not $app.HasExited) {
            [void]$app.CloseMainWindow()
            if (-not $app.WaitForExit(8000)) { Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue }
        }
    }
    catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
    foreach ($disposable in @($secondHelper, $witness)) {
        if ($null -ne $disposable) {
            try { $disposable.Dispose() } catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
        }
    }
    if ($null -ne $foreignProcess -and -not $foreignProcess.HasExited) {
        try { $foreignProcess.Kill() } catch { $problems.Add('cleanup: ' + $_.Exception.Message) }
    }
}

Add-Jsonl -Record ([ordered]@{ utc = [DateTimeOffset]::UtcNow.ToString('o'); stage = 'summary'; silentSteps = $silentSteps; silentShellSteps = $silentShellSteps; lateSteps = $lateSteps; eventSteps = $eventSteps; eventStepsFromProbe = $eventStepsFromProbe; couldNotRun = $couldNotRun; problems = @($problems) })
Write-Host ''
Write-Host ('Evidence: ' + $evidenceDir)
Write-Host ('Silent steps (witness 0, probe entry present): {0}, of the shell: {1}; steps with a late last event: {2}; steps with a witness event: {3}, of them also from the probe: {4}' -f $silentSteps, $silentShellSteps, $lateSteps, $eventSteps, $eventStepsFromProbe)
if ($problems.Count -gt 0) {
    Write-Host ('VERDICT FAIL ({0} problems)' -f $problems.Count) -ForegroundColor Red
    $problems | ForEach-Object { Write-Host ('  - ' + $_) }
    exit 1
}

if ($couldNotRun.Length -gt 0) { Write-Host "VERDICT could not run: $couldNotRun" -ForegroundColor Yellow; exit 2 }

if ($silentShellSteps -eq 0) {
    Write-Host ('VERDICT undecided: no raise of the shell was silent in this run ({0} silent steps of other windows), so the first silent raise of the shell has no live evidence.' -f $silentSteps) -ForegroundColor Yellow
    exit 2
}

Write-Host ('VERDICT PASS: {0} starts, {1} raises and {2} Alt+Tab switches: the last foregroundChanged named GetForegroundWindow each time, and the app exited with code 0.' -f $Starts, $Raises, $AltTabs) -ForegroundColor Green
exit 0
