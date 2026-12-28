<#
.SYNOPSIS
    Ticket 1.3 (E01-REQ-16, AD-31): the probe of the windows of a web page and of a Store app that the user runs on the TV PC.

.DESCRIPTION
    AD-31 depends on facts that headless Edge cannot show: whether the list of CDP targets and Browser.setWindowBounds are enough for a new window
    of a page under --kiosk, and whether the window of a Store app is known by its AppUserModel.ID. The probe opens a test page from the disk in
    Edge with a new, empty profile in a temporary folder, drives it through tools/probe-tiles.mjs, starts one Store app, records windows, targets
    and history, and writes one JSON report with no personal data: it reads no title of a window or of a target, an address is only a marker
    (start, second, ...), a target id and a window handle become <target-n> and <window-n>, and a final scan looks for personal values before the
    report is written. It uses no Netflix account and no profile of MediaStation. It stops only the processes that it started and removes only its
    own temporary folder.

    Steps (one STEP line each): edge, history, new-tab, new-window, bounds, close-window, store-app, cleanup. PASS means that the fact was
    measured, not that it agrees with the assumption: a command of CDP that Edge refuses is a fact; a command that had no page or got no answer
    is not. edge needs the test page open, history needs the second page open. listChangedMs (the first change of any target) and openMs (the
    new page of the step is in the list) count from the start of the command, so they are an upper bound that holds the start of Node. Exit code 0: all PASS. 1: a FAIL or a leak (no report on a leak). 2: the probe could not run (no
    report).

    The instruction for the user is sonda-kafelkow-um760.md in the folder of epic-ustawienia-w-aplikacji.

.PARAMETER Manual
    A person runs the probe by hand. Without it (and outside tools/live-run.ps1) the probe stops as could-not-run not-under-runner (AD-21).

.PARAMETER SelfTest
    Runs the whole probe on the data of tools/fixtures/probe-tiles.fixture.json, and the real functions on harmless processes with no window.
    No Edge, no Store app, no network but 127.0.0.1, no data of MediaStation.

.PARAMETER StoreApp
    The AppUserModel.ID of the Store app to start (default: the Calculator). Get-StartApps lists them.

.PARAMETER OutDir
    The folder of the report (default: a new folder tiles-probe-<date> under %LOCALAPPDATA%\MediaStation\logs).

.PARAMETER LockWaitMinutes
    How long to wait for foreground.lock of the live run (default 240).

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/probe-tiles.ps1 -Manual
#>
param(
    [switch]$Manual,
    [switch]$SelfTest,
    [ValidatePattern('^[^!\s]+![^!\s]+$')][string]$StoreApp = 'Microsoft.WindowsCalculator_8wekyb3d8bbwe!App',
    [string]$OutDir = '',
    [ValidateRange(1, 1440)][int]$LockWaitMinutes = 240
)

$ErrorActionPreference = 'Stop'
$Steps = @('edge', 'history', 'new-tab', 'new-window', 'bounds', 'close-window', 'store-app', 'cleanup')
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
if (-not (Test-UnderRunner -Steps $Steps -SelfTest:$SelfTest -Manual:$Manual)) { exit 2 }
Set-ChecksPSModulePath

$script:HelperManual = [bool]$Manual
$script:HelperProcess = $null
# The one folder under which the probe makes and removes its temporary folder.
$script:TempRoot = [System.IO.Path]::GetTempPath()
$script:PageMarkers = @('start', 'second', 'new-tab', 'new-window', 'blank', 'edge', 'other')
$script:PortLimitMs = 30000
$script:ChangeLimitMs = 5000
$script:SettleMs = 1000
$script:HelperLimitMs = 30000
$script:StoreWindowLimitMs = 15000
$script:StoreGoneLimitMs = 5000
$script:GoneLimitMs = 10000
$script:TreeLimitMs = 5000
$script:RootEndMs = 5000

# --- Processes of the probe. ---

function ConvertTo-ProbeArgument {
    # One argument quoted by the rules of CommandLineToArgvW: Start-Process joins the arguments with a space and adds no quotes.
    param([AllowEmptyString()][string]$Value)
    if ($Value.Length -gt 0 -and $Value -notmatch '[\s"]') { return $Value }
    $escaped = [regex]::Replace($Value, '(\\*)"', '$1$1\"')
    $escaped = [regex]::Replace($escaped, '(\\+)$', '$1$1')
    return '"' + $escaped + '"'
}

function Start-ProbeProcess {
    # A process without __COMPAT_LAYER (DW-476). With -OutPath and -ErrPath its output goes to these files.
    param([string]$FilePath, [string[]]$Arguments, [string]$OutPath = '', [string]$ErrPath = '')
    $quoted = @($Arguments | ForEach-Object { ConvertTo-ProbeArgument $_ })
    $process = Start-CheckChildProcess -FilePath $FilePath -ArgumentList $quoted -RedirectStandardOutput $OutPath -RedirectStandardError $ErrPath -NoNewWindow:($OutPath -ne '')
    # Windows PowerShell 5.1 keeps no exit code of a process whose handle was not read while it ran.
    $null = $process.Handle
    return $process
}

function Get-ProbeTreeIdsFrom {
    # The pid of a process that the probe started and of its descendants, in a list of Win32_Process. A child that started before its parent only reuses the pid.
    param([object[]]$Processes, [int]$RootId, [datetime]$RootStart)
    $ids = New-Object System.Collections.Generic.List[int]
    $ids.Add($RootId)
    $created = @{ $RootId = $RootStart.AddSeconds(-1) }
    for ($i = 0; $i -lt $ids.Count; $i++) {
        foreach ($child in @($Processes | Where-Object { [int]$_.ParentProcessId -eq $ids[$i] -and $_.CreationDate -ge $created[$ids[$i]] })) {
            if (-not $ids.Contains([int]$child.ProcessId)) { $ids.Add([int]$child.ProcessId); $created[[int]$child.ProcessId] = $child.CreationDate }
        }
    }
    return $ids.ToArray()
}

function Stop-ProbeTree {
    # Stops a process that the probe started, and its descendants. A process that ended is left alone.
    param([System.Diagnostics.Process]$Process)
    if ($null -eq $Process -or $Process.HasExited) { return }
    # Read before the slow list of processes: a process that ends meanwhile (a child of Edge after its parent) has no start time any more.
    $started = $Process.StartTime
    if ($null -eq $started) { return }
    # An open handle keeps the pid of the root from a second use while its children are searched.
    $null = $Process.Handle
    # One read of the list can fail or lack a child. So it is read again after each stop. Only a complete read that was taken after the root
    # ended, and that shows no child, ends the search: the root can start no child any more. An entry of an earlier read stays, so a grandchild
    # is still found when its parent is gone; a later entry of the same pid replaces it.
    $seen = @{}
    $reads = 0
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $ended = $Process.HasExited
        $list = @()
        try { $list = @(Get-CimInstance Win32_Process -ErrorAction Stop) } catch { Write-Verbose 'the list of processes cannot be read' }
        foreach ($entry in $list) { $seen[[int]$entry.ProcessId] = $entry }
        $current = @($list | ForEach-Object { [int]$_.ProcessId })
        # A complete list holds the process that reads it.
        $complete = $current -contains $PID
        $children = @(Get-ProbeTreeIdsFrom -Processes @($seen.Values) -RootId $Process.Id -RootStart $started | Where-Object { $_ -ne $Process.Id -and $current -contains $_ })
        if ($ended -and $complete -and $children.Count -eq 0) { return }
        for ($i = $children.Count - 1; $i -ge 0; $i--) { Stop-Process -Id $children[$i] -Force -ErrorAction SilentlyContinue }
        # After the stop, so that a child which only a late read shows is stopped too. The limit does not count for the first two reads: a stop
        # with no read after it proves nothing.
        $reads++
        if ($reads -gt 2 -and $watch.ElapsedMilliseconds -ge $script:TreeLimitMs) { break }
        if (-not $ended) {
            Stop-Process -Id $Process.Id -Force -ErrorAction SilentlyContinue
            [void]$Process.WaitForExit($script:RootEndMs)
        }
        Start-Sleep -Milliseconds 100
    }
    $why = @()
    if (-not $ended) { $why += 'it did not end' }
    if (-not $complete) { $why += 'the list of processes cannot be read whole' }
    if ($children.Count -gt 0) { $why += 'still in the list: ' + ($children -join ', ') }
    $script:TreeLeft = $true
    Write-Host "PROBLEM process $($Process.Id) or a child of it can still run ($($why -join '; '))."
}

function Test-ProbeOwnFolder {
    # $true only for a folder that the probe itself named, directly in the temporary folder. The probe removes nothing else.
    param([string]$Path)
    if ([string]::IsNullOrEmpty($Path)) { return $false }
    $full = [System.IO.Path]::GetFullPath($Path).TrimEnd('\')
    $root = [System.IO.Path]::GetFullPath($script:TempRoot).TrimEnd('\')
    return ([System.IO.Path]::GetDirectoryName($full) -ieq $root -and [System.IO.Path]::GetFileName($full) -cmatch '^probe-tiles-[0-9a-f]{32}$')
}

function Invoke-ProbeHelper {
    # One action of tools/probe-tiles.mjs, with a time limit. Its output goes to files in the folder of the run.
    param([string]$NodePath, [int]$Port, [string]$Action, [string]$Page, [string]$WorkDir)
    $arguments = @((Join-Path $PSScriptRoot 'probe-tiles.mjs'))
    if ($script:HelperManual) { $arguments += '--manual' }
    $arguments += @('--port', [string]$Port, $Action)
    if ($Page) { $arguments += @('--page', $Page) }
    $name = [Guid]::NewGuid().ToString('N')
    $outPath = Join-Path $WorkDir "$name.out"
    $process = Start-ProbeProcess -FilePath $NodePath -Arguments $arguments -OutPath $outPath -ErrPath (Join-Path $WorkDir "$name.err")
    $script:HelperProcess = $process
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    # Short waits, so Ctrl+C does not wait for the whole limit.
    while (-not $process.WaitForExit(200)) {
        if ($watch.ElapsedMilliseconds -ge $script:HelperLimitMs) { Stop-ProbeTree -Process $process; return @{ exit = $null; text = '' } }
    }
    $lines = @([System.IO.File]::ReadAllLines($outPath) | Where-Object { $_.Length -gt 0 })
    $text = ''
    if ($lines.Count -gt 0) { $text = $lines[$lines.Count - 1] }
    return @{ exit = $process.ExitCode; text = $text }
}

# --- Windows and the Store app (read only, but for the start of the app). No title of a window is read. ---

function Initialize-ProbeNativeType {
    if ('TilesProbe.Native' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace TilesProbe {
    public class WindowFacts {
        public long hwnd; public int pid; public string className; public bool visible; public bool minimized; public bool cloaked;
        public bool hasOwner; public bool foreground; public int[] rect; public int[] monitor; public string aumid; public int corePid;
    }

    public static class Native {
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int size; public Rect monitor; public Rect work; public uint flags; }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PropertyKey { public Guid format; public uint id; }
        [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort type; public ushort r1, r2, r3; public IntPtr pointer; public IntPtr extra; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        }

        [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IApplicationActivationManager {
            [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId, [MarshalAs(UnmanagedType.LPWStr)] string arguments, int options, out uint processId);
        }

        [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
        class ApplicationActivationManager { }

        delegate bool EnumProc(IntPtr hWnd, IntPtr param);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr param);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int maxCount);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hWnd, uint command);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string className, string name);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hWnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant value);

        // PKEY_AppUserModel_ID of the window.
        public static string Aumid(IntPtr hWnd) {
            Guid iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
            IPropertyStore store;
            if (SHGetPropertyStoreForWindow(hWnd, ref iid, out store) != 0 || store == null) return "";
            try {
                PropertyKey key = new PropertyKey();
                key.format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
                key.id = 5;
                PropVariant value;
                if (store.GetValue(ref key, out value) != 0) return "";
                string text = "";
                if (value.type == 31 && value.pointer != IntPtr.Zero) text = Marshal.PtrToStringUni(value.pointer);
                PropVariantClear(ref value);
                return text;
            } finally { Marshal.ReleaseComObject(store); }
        }

        static int ProcessOf(IntPtr hWnd) {
            uint pid;
            GetWindowThreadProcessId(hWnd, out pid);
            return (int)pid;
        }

        // Every top-level window, in physical pixels.
        public static WindowFacts[] Windows() {
            List<WindowFacts> found = new List<WindowFacts>();
            IntPtr before = SetThreadDpiAwarenessContext(new IntPtr(-4));
            try {
                IntPtr foreground = GetForegroundWindow();
                EnumWindows(delegate (IntPtr hWnd, IntPtr param) {
                    WindowFacts facts = new WindowFacts();
                    facts.hwnd = hWnd.ToInt64();
                    facts.pid = ProcessOf(hWnd);
                    StringBuilder name = new StringBuilder(256);
                    GetClassNameW(hWnd, name, 256);
                    facts.className = name.ToString();
                    facts.visible = IsWindowVisible(hWnd);
                    facts.minimized = IsIconic(hWnd);
                    int cloaked;
                    facts.cloaked = DwmGetWindowAttribute(hWnd, 14, out cloaked, 4) == 0 && cloaked != 0;
                    facts.hasOwner = GetWindow(hWnd, 4) != IntPtr.Zero;
                    facts.foreground = hWnd == foreground;
                    Rect rect;
                    GetWindowRect(hWnd, out rect);
                    facts.rect = new int[] { rect.left, rect.top, rect.right, rect.bottom };
                    MonitorInfo info = new MonitorInfo();
                    info.size = Marshal.SizeOf(typeof(MonitorInfo));
                    GetMonitorInfoW(MonitorFromWindow(hWnd, 2), ref info);
                    facts.monitor = new int[] { info.monitor.left, info.monitor.top, info.monitor.right, info.monitor.bottom };
                    facts.aumid = facts.visible ? Aumid(hWnd) : "";
                    IntPtr core = FindWindowExW(hWnd, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
                    facts.corePid = core == IntPtr.Zero ? 0 : ProcessOf(core);
                    found.Add(facts);
                    return true;
                }, IntPtr.Zero);
            } finally {
                if (before != IntPtr.Zero) SetThreadDpiAwarenessContext(before);
            }
            return found.ToArray();
        }

        // { HRESULT, process id } of the start of a packaged app. Option 2 (AO_NOERRORUI): no dialog on a failure.
        public static int[] Activate(string appUserModelId) {
            uint pid = 0;
            IApplicationActivationManager manager = (IApplicationActivationManager)new ApplicationActivationManager();
            try {
                int result = manager.ActivateApplication(appUserModelId, null, 2, out pid);
                return new int[] { result, (int)pid };
            } finally { Marshal.ReleaseComObject(manager); }
        }
    }
}
'@
}

# --- The machine as the probe reads it. The self-test replaces entries. ---

function New-ProbeLiveIo {
    $script:Clock = [System.Diagnostics.Stopwatch]::StartNew()
    return @{
        Identity     = { @{ computer = $env:COMPUTERNAME; user = $env:USERNAME } }
        Machine      = {
            $version = [Environment]::OSVersion.Version
            $principal = [System.Security.Principal.WindowsPrincipal][System.Security.Principal.WindowsIdentity]::GetCurrent()
            @{ board = [string](Get-CimInstance Win32_BaseBoard).Product; windows = ('{0}.{1}.{2}' -f $version.Major, $version.Minor, $version.Build)
                elevated = $principal.IsInRole([System.Security.Principal.WindowsBuiltInRole]::Administrator) }
        }
        LockWait     = {
            $reason = Wait-ForegroundLock -LockWaitMinutes $script:LockWaitMinutes
            if ($reason) { return $reason }
            return ''
        }
        Running      = { @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue | ForEach-Object { $_.ProcessName }) }
        EdgePath     = { Get-CheckEdgeExe }
        FileVersion  = { param($Path) [string][System.Diagnostics.FileVersionInfo]::GetVersionInfo($Path).ProductVersion }
        NodePath     = {
            $command = Get-Command node.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($null -eq $command) { return '' }
            return $command.Source
        }
        NodeVersion  = { param($Path) [string](& $Path --version) }
        Windows      = { [TilesProbe.Native]::Windows() }
        Processes    = { @(Get-CimInstance Win32_Process) }
        StartEdge    = { param($Exe, $Arguments) Start-ProbeProcess -FilePath $Exe -Arguments $Arguments }
        PortFile     = {
            param($Path)
            # Edge can still hold the file while it writes it: read it again on the next pass.
            if (Test-Path -LiteralPath $Path) { try { Get-Content -LiteralPath $Path } catch { Write-Verbose 'the port file is busy' } }
        }
        Helper       = { param($NodePath, $Port, $Action, $Page, $WorkDir) Invoke-ProbeHelper -NodePath $NodePath -Port $Port -Action $Action -Page $Page -WorkDir $WorkDir }
        Activate     = { param($Aumid) [TilesProbe.Native]::Activate($Aumid) }
        Started      = { param($Id) try { (Get-Process -Id $Id -ErrorAction Stop).StartTime } catch { $null } }
        Stop         = { param($Process) Stop-ProbeTree -Process $Process }
        StopId       = { param($Id) Stop-ProbeTree -Process (Get-Process -Id $Id -ErrorAction SilentlyContinue) }
        RemoveFolder = { param($Path) Remove-Item -LiteralPath $Path -Recurse -Force }
        Time         = { [datetime]::Now }
        Now          = { $script:Clock.ElapsedMilliseconds }
        Sleep        = { param($Milliseconds) Start-Sleep -Milliseconds $Milliseconds }
        BeforeSave   = $null
    }
}

# --- Markers, shapes and known personal values. ---

function New-ProbeContext {
    return @{
        Tokens   = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([System.StringComparer]::Ordinal)
        Counters = @{}
        Known    = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
    }
}

function Add-ProbeKnown {
    param([hashtable]$Context, [AllowNull()][AllowEmptyString()][string]$Value)
    if ($null -eq $Value) { return }
    $trimmed = $Value.Trim()
    if ($trimmed.Length -ge 2) { [void]$Context.Known.Add($trimmed) }
}

function Get-ProbeToken {
    # The marker of an id: the same id has the same marker in the whole report.
    param([hashtable]$Context, [string]$Kind, [AllowNull()][AllowEmptyString()][string]$Value)
    if ([string]::IsNullOrEmpty($Value)) { return '' }
    $key = $Kind + '|' + $Value
    if (-not $Context.Tokens.ContainsKey($key)) {
        $Context.Counters[$Kind] = 1 + [int]$Context.Counters[$Kind]
        $Context.Tokens[$key] = '<{0}-{1}>' -f $Kind, $Context.Counters[$Kind]
    }
    return $Context.Tokens[$key]
}

function Get-ProbeShapedText {
    # A text that the probe does not know reaches the report only as its shape.
    param([AllowNull()][AllowEmptyString()][string]$Value, [string]$Pattern)
    if ([string]::IsNullOrEmpty($Value)) { return '' }
    if ($Value -cmatch $Pattern) { return $Value }
    return '<other:len={0}>' -f $Value.Length
}

function Get-ProbeError {
    # The text of an error of CDP, when it can hold no path and no address.
    param([AllowNull()][AllowEmptyString()][string]$Value)
    if ([string]::IsNullOrEmpty($Value)) { return $null }
    if ($Value -match 'file:|https?:') { return '<other:len={0}>' -f $Value.Length }
    return Get-ProbeShapedText $Value '^[A-Za-z0-9 .,:;''"()_<>=-]{1,200}$'
}

function Get-ProbeNumber {
    param($Value)
    if ([string]$Value -match '^-?\d{1,9}(\.\d+)?$') { return [int][double]$Value }
    return $null
}

function Get-ProbeAumid {
    # The requested app is literal; every other AppUserModel.ID is only its shape.
    param([AllowNull()][AllowEmptyString()][string]$Value)
    if ([string]::IsNullOrEmpty($Value)) { return '' }
    if ($Value -ieq $script:StoreApp) { return $script:StoreApp }
    return '<other:len={0}>' -f $Value.Length
}

# --- Targets and windows. ---

function ConvertTo-ProbeHistory {
    param($History)
    $entries = @($History.entries | ForEach-Object { if ($script:PageMarkers -ccontains $_) { $_ } else { 'other' } })
    return [ordered]@{ count = Get-ProbeNumber $History.count; index = Get-ProbeNumber $History.index; entries = $entries }
}

function ConvertTo-ProbeTarget {
    # One target of the helper, built from the allowed fields only.
    param([hashtable]$Context, $Target)
    $page = 'other'
    if ($script:PageMarkers -ccontains $Target.page) { $page = [string]$Target.page }
    $record = [ordered]@{ id = Get-ProbeToken $Context 'target' $Target.targetId; type = Get-ProbeShapedText $Target.type '^[a-z_]{1,32}$'; page = $page }
    if ($null -ne $Target.windowId) { $record.windowId = Get-ProbeNumber $Target.windowId }
    if ($null -ne $Target.bounds) {
        $record.bounds = [ordered]@{ windowState = Get-ProbeShapedText $Target.bounds.windowState '^(normal|minimized|maximized|fullscreen)$' }
        foreach ($field in @('left', 'top', 'width', 'height')) { $record.bounds[$field] = Get-ProbeNumber $Target.bounds.$field }
    }
    if ($null -ne $Target.history) { $record.history = ConvertTo-ProbeHistory $Target.history }
    foreach ($field in @('windowError', 'historyError')) { if ($null -ne $Target.$field) { $record[$field] = Get-ProbeError $Target.$field } }
    return $record
}

function Get-ProbeSignature {
    # What a change of the list of targets looks like.
    param([object[]]$Targets)
    return (@($Targets | Where-Object { $null -ne $_ } | ForEach-Object { '{0}|{1}|{2}|{3}|{4}' -f $_.id, $_.page, $_.windowId, $_.bounds.windowState, $_.history.index } | Sort-Object) -join ';')
}

function ConvertTo-ProbeWindow {
    # The common description of a window, from the allowed fields only.
    param([hashtable]$Context, $Window, [hashtable]$Snapshot)
    $rect = @($Window.rect)
    $monitor = @($Window.monitor)
    $covers = $monitor[2] -gt $monitor[0] -and $rect[0] -le $monitor[0] -and $rect[1] -le $monitor[1] -and $rect[2] -ge $monitor[2] -and $rect[3] -ge $monitor[3]
    return [ordered]@{
        id            = Get-ProbeToken $Context 'window' ([string]$Window.hwnd)
        class         = Get-ProbeShapedText $Window.className '^(?!.*[0-9A-Fa-f]{8})[\w .#:\-{}]{1,128}$'
        visible       = [bool]$Window.visible
        minimized     = [bool]$Window.minimized
        cloaked       = [bool]$Window.cloaked
        hasOwner      = [bool]$Window.hasOwner
        coversMonitor = [bool]$covers
        rect          = [ordered]@{ left = [int]$rect[0]; top = [int]$rect[1]; width = [int]($rect[2] - $rect[0]); height = [int]($rect[3] - $rect[1]) }
        foreground    = [bool]$Window.foreground
        inRootTree    = @($Snapshot.tree) -contains [int]$Window.pid
        sameProfile   = @($Snapshot.profile) -contains [int]$Window.pid
        aumid         = Get-ProbeAumid $Window.aumid
    }
}

function Get-ProbeProfileIds {
    # The browser processes on the profile of the probe, also the ones that left the tree of the start.
    param([hashtable]$Run, [object[]]$Processes)
    if (-not $Run.Profile) { return }
    $browsers = @($Processes | Where-Object { @('msedge.exe', 'chrome.exe') -contains $_.Name })
    Get-ProfileProcesses -ProfileDir $Run.Profile -Processes $browsers | ForEach-Object { [int]$_.ProcessId }
}

function Get-ProbeSnapshot {
    param([hashtable]$Io, [hashtable]$Run)
    $processes = @(& $Io.Processes)
    $tree = @()
    if ($null -ne $Run.Edge) { $tree = @(Get-ProbeTreeIdsFrom -Processes $processes -RootId $Run.Edge.Id -RootStart $Run.EdgeStart) }
    return @{ processes = $processes; tree = $tree; profile = @(Get-ProbeProfileIds -Run $Run -Processes $processes); windows = @(& $Io.Windows) }
}

function Get-ProbeEdgeWindows {
    # The windows of the Edge of the probe: the visible ones and its main windows. Windows of other programs are not recorded.
    param([hashtable]$Run, [hashtable]$Snapshot)
    foreach ($window in $Snapshot.windows) {
        if (@($Snapshot.tree) -notcontains [int]$window.pid -and @($Snapshot.profile) -notcontains [int]$window.pid) { continue }
        if (-not $window.visible -and $window.className -cne 'Chrome_WidgetWin_1') { continue }
        ConvertTo-ProbeWindow -Context $Run.Context -Window $window -Snapshot $Snapshot
    }
}

# --- The helper and one action. ---

function Invoke-ProbeHelperAnswer {
    param([hashtable]$Io, [hashtable]$Run, [string]$Action, [string]$Page = '')
    $reply = & $Io.Helper $Run.NodePath $Run.Port $Action $Page $Run.Folder
    $said = $null
    if ($reply.text) {
        try { $said = $reply.text | ConvertFrom-Json } catch { Write-Verbose 'the line of the helper is not JSON' }
    }
    if ($reply.exit -eq 0 -and $null -ne $said) { return @{ answered = $true; data = $said; failure = $null } }
    # Why there is no answer, for the report: the time limit, the exit code with the error of the helper, or a line that is not JSON.
    if ($null -eq $reply.exit) { $failure = 'timeout' }
    elseif ($reply.exit -ne 0) {
        $failure = 'exit {0}' -f $reply.exit
        if ($null -ne $said -and $said.error) { $failure += ': ' + (Get-ProbeError $said.error) }
    }
    else { $failure = 'no JSON' }
    return @{ answered = $false; data = $null; failure = $failure }
}

function Get-ProbeTargets {
    # The targets now, or $null when the helper does not answer.
    param([hashtable]$Io, [hashtable]$Run)
    $reply = Invoke-ProbeHelperAnswer -Io $Io -Run $Run -Action 'targets'
    if (-not $reply.answered) { return $null }
    $targets = New-Object System.Collections.Generic.List[object]
    foreach ($target in @($reply.data.targets)) { $targets.Add((ConvertTo-ProbeTarget -Context $Run.Context -Target $target)) }
    return , $targets.ToArray()
}

function Get-ProbeState {
    # Targets and windows now, for the report.
    param([hashtable]$Io, [hashtable]$Run)
    $targets = Get-ProbeTargets -Io $Io -Run $Run
    $snapshot = Get-ProbeSnapshot -Io $Io -Run $Run
    # targets is null, and not an empty list, when the helper gave no answer.
    $record = [ordered]@{ targets = $null; windows = @(Get-ProbeEdgeWindows -Run $Run -Snapshot $snapshot) }
    if ($null -ne $targets) { $record.targets = $targets; $Run.Targets = $targets }
    return @{ record = $record; answered = ($null -ne $targets); snapshot = $snapshot }
}

function Invoke-ProbeAction {
    # One action, then up to 5 s until -Expect is true for the list of targets, then 1 s, then targets and windows. A failed command is a fact of
    # the report. The wait is not for any change: a new page can be in the list as about:blank first, and Edge can open a page of its own.
    param([hashtable]$Io, [hashtable]$Run, [string]$Action, [scriptblock]$Expect, [string]$Page = '')
    Write-Host "  $Action $Page"
    $before = Get-ProbeSignature $Run.Targets
    $start = & $Io.Now
    $reply = Invoke-ProbeHelperAnswer -Io $Io -Run $Run -Action $Action -Page $Page
    $record = [ordered]@{ answered = $reply.answered; ok = $null; error = $reply.failure; listChangedMs = $null }
    if ($reply.answered) { $record.ok = [bool]$reply.data.ok; $record.error = Get-ProbeError $reply.data.error }
    if (-not $reply.answered -or -not $record.ok) { Write-Host "  the command did not work: $($record.error)" }
    $waited = & $Io.Now
    $expectedMs = $null
    while ($true) {
        $targets = Get-ProbeTargets -Io $Io -Run $Run
        if ($null -ne $targets) {
            if ($null -eq $record.listChangedMs -and (Get-ProbeSignature $targets) -cne $before) { $record.listChangedMs = (& $Io.Now) - $start }
            if (& $Expect $targets) { $expectedMs = (& $Io.Now) - $start; break }
        }
        if ((& $Io.Now) - $waited -ge $script:ChangeLimitMs) { break }
        & $Io.Sleep 250
    }
    & $Io.Sleep $script:SettleMs
    $state = Get-ProbeState -Io $Io -Run $Run
    $record.targets = $state.record.targets
    $record.windows = $state.record.windows
    # ran: a command went to a page, Edge answered it and the state after it was read. Without that the step measured nothing.
    $ran = $reply.answered -and -not $reply.data.noPage -and -not $reply.data.noAnswer -and $state.answered
    return @{ record = $record; data = $reply.data; ran = $ran; expectedMs = $expectedMs; snapshot = $state.snapshot }
}

# --- The steps of the page. ---

function Test-ProbePage {
    # Whether a page with this marker is in the list. -Known: ids of pages that do not count.
    param([object[]]$Targets, [string]$Marker, [string[]]$Known = @())
    return @($Targets | Where-Object { $_.type -ceq 'page' -and $_.page -ceq $Marker -and $Known -notcontains $_.id }).Count -gt 0
}

function Invoke-ProbeEdgeStep {
    # Edge as the product starts it (port 0), on the new profile, then the test page from the disk.
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results)
    $Run.Folder = Join-Path $script:TempRoot ('probe-tiles-' + [Guid]::NewGuid().ToString('N'))
    $Run.Profile = Join-Path $Run.Folder 'profile'
    [void](New-Item -ItemType Directory -Path $Run.Profile -Force)
    $Report.edge = [ordered]@{ version = Get-ProbeShapedText (& $Io.FileVersion $Run.EdgePath) '^\d+(\.\d+){1,3}$'; portMs = $null }
    $Run.EdgeStart = & $Io.Time
    $start = & $Io.Now
    $Run.Edge = & $Io.StartEdge $Run.EdgePath @(Get-CheckBrowserArguments -ProfileDir $Run.Profile -Port 0)
    $portFile = Join-Path $Run.Profile 'DevToolsActivePort'
    while ($true) {
        # Two lines, as in cdp.mjs: with one line Edge can still be writing the port.
        $lines = @(& $Io.PortFile $portFile)
        if ($lines.Count -ge 2 -and [string]$lines[0] -match '^[1-9]\d{0,4}$') { $Run.Port = [int]$lines[0]; break }
        if ((& $Io.Now) - $start -ge $script:PortLimitMs) { break }
        & $Io.Sleep 200
    }
    if ($Run.Port -eq 0) { Write-Host 'Edge gave no CDP port in 30 s. The steps of the page are skipped.'; return }
    $Report.edge.portMs = (& $Io.Now) - $start
    # The list of targets can be empty right after the port file.
    $start = & $Io.Now
    while ($true) {
        $targets = Get-ProbeTargets -Io $Io -Run $Run
        if (@($targets | Where-Object { $_.type -ceq 'page' }).Count -gt 0 -or (& $Io.Now) - $start -ge $script:ChangeLimitMs) { break }
        & $Io.Sleep 250
    }
    & $Io.Sleep $script:SettleMs
    $Report.afterStart = (Get-ProbeState -Io $Io -Run $Run).record
    $open = Invoke-ProbeAction -Io $Io -Run $Run -Action 'open-start' -Expect { param($Targets) Test-ProbePage $Targets 'start' }
    $Report.openStart = $open.record
    if ($open.ran -and $open.record.ok -and (Test-ProbePage $open.record.targets 'start')) { $Results['edge'] = 'PASS' }
}

function Invoke-ProbeHistoryStep {
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results)
    $history = [ordered]@{}
    $Report.history = $history
    $second = Invoke-ProbeAction -Io $Io -Run $Run -Action 'go-second' -Expect { param($Targets) Test-ProbePage $Targets 'second' }
    $history.goSecond = $second.record
    $back = Invoke-ProbeAction -Io $Io -Run $Run -Action 'back' -Expect { param($Targets) -not (Test-ProbePage $Targets 'second') }
    $history.back = $back.record
    if ($null -ne $back.data -and $null -ne $back.data.before) {
        $history.back.atFirstPage = [bool]$back.data.atFirstPage
        $history.back.before = ConvertTo-ProbeHistory $back.data.before
    }
    if ($second.ran -and $second.record.ok -and $back.ran) { $Results['history'] = 'PASS' }
}

function Invoke-ProbeOpenStep {
    # window.open as a tab or as a window with a size. A page that does not appear in 5 s is a fact, so the step passes. Only the page with
    # the marker of the step counts: Edge can open a page of its own.
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results,
        [string]$Step, [string]$Field, [string]$Action)
    $knownTargets = @($Run.Targets | ForEach-Object { $_.id })
    $before = Get-ProbeSnapshot -Io $Io -Run $Run
    $knownWindows = @(Get-ProbeEdgeWindows -Run $Run -Snapshot $before | Where-Object { $_.visible } | ForEach-Object { $_.id })
    $open = Invoke-ProbeAction -Io $Io -Run $Run -Action $Action -Expect { param($Targets) Test-ProbePage $Targets $Step $knownTargets }
    $new = @($open.record.targets | Where-Object { $_.type -ceq 'page' -and $_.page -ceq $Step -and $knownTargets -notcontains $_.id })
    $record = [ordered]@{ opened = ($new.Count -gt 0); openMs = $null; returnedWindow = $null }
    if ($new.Count -gt 0) {
        $record.openMs = $open.expectedMs
        $Run.Opened[$Step] = $new[0].id
        $Run.NewWindows[$Step] = @($open.record.windows | Where-Object { $_.visible -and $knownWindows -notcontains $_.id } | ForEach-Object { $_.id })
    }
    if ($null -ne $open.data -and $null -ne $open.data.returnedWindow) { $record.returnedWindow = [bool]$open.data.returnedWindow }
    foreach ($key in $open.record.Keys) { $record[$key] = $open.record[$key] }
    $Report[$Field] = $record
    if ($open.ran) { $Results[$Step] = 'PASS' }
}

function Invoke-ProbeBoundsStep {
    # Browser.setWindowBounds with fullscreen on the new window, or on the new tab when no window appeared.
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results)
    # A loop and not a pipeline: Windows PowerShell 5.1 writes the empty result of a pipeline as {} in JSON.
    $page = $null
    foreach ($candidate in @('new-window', 'new-tab')) { if ($Run.Opened.ContainsKey($candidate)) { $page = $candidate; break } }
    $record = [ordered]@{ page = $page; before = $null; after = $null; coversMonitor = $null }
    $Report.bounds = $record
    if ($null -eq $page) { Write-Host 'No new page, so there is no window for the bounds.'; return }
    $id = $Run.Opened[$page]
    $record.before = @($Run.Targets | Where-Object { $_.id -ceq $id })[0].bounds.windowState
    $action = Invoke-ProbeAction -Io $Io -Run $Run -Action 'bounds' -Page $page -Expect { param($Targets) @($Targets | Where-Object { $_.id -ceq $id -and $_.bounds.windowState -ceq 'fullscreen' }).Count -gt 0 }
    $record.after = @($action.record.targets | Where-Object { $_.id -ceq $id })[0].bounds.windowState
    # The windows that appeared with the page. A tab has none: then the visible windows of Edge. A new window with no new handle gives no
    # fact, because the kiosk window covers the monitor too.
    $own = @($Run.NewWindows[$page])
    if ($own.Count -gt 0 -or $page -ceq 'new-tab') {
        $windows = @($action.record.windows | Where-Object { $_.visible -and ($own.Count -eq 0 -or $own -contains $_.id) })
        $record.coversMonitor = @($windows | Where-Object { $_.coversMonitor }).Count -gt 0
    }
    foreach ($key in $action.record.Keys) { $record[$key] = $action.record[$key] }
    if ($action.ran) { $Results['bounds'] = 'PASS' }
}

function Invoke-ProbeCloseStep {
    # Page.close of each new page, and the window on top after each close.
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results)
    $Report.closeWindow = @()
    $all = $true
    foreach ($page in @('new-window', 'new-tab')) {
        if (-not $Run.Opened.ContainsKey($page)) { continue }
        $closing = $Run.Opened[$page]
        $action = Invoke-ProbeAction -Io $Io -Run $Run -Action 'close' -Page $page -Expect { param($Targets) @($Targets | Where-Object { $_.id -ceq $closing }).Count -eq 0 }
        if (-not $action.ran) { $all = $false }
        $record = [ordered]@{ page = $page; closed = $null; foreground = '' }
        if ($action.ran) { $record.closed = @($action.record.targets | Where-Object { $_.id -ceq $closing }).Count -eq 0 }
        $top = @($action.snapshot.windows | Where-Object { $_.foreground }) | Select-Object -First 1
        if ($null -ne $top) {
            $record.foreground = 'other'
            if (@($action.snapshot.tree) -contains [int]$top.pid -or @($action.snapshot.profile) -contains [int]$top.pid) { $record.foreground = Get-ProbeToken $Run.Context 'window' ([string]$top.hwnd) }
        }
        foreach ($key in $action.record.Keys) { $record[$key] = $action.record[$key] }
        $Report.closeWindow = @($Report.closeWindow) + @($record)
    }
    if (@($Report.closeWindow).Count -gt 0 -and $all) { $Results['close-window'] = 'PASS' }
}

# --- The Store app. ---

function Test-ProbeShownWindow {
    # A window that the user can see or bring back. A suspended app keeps a cloaked frame.
    param($Window)
    return ([bool]$Window.visible -and (-not $Window.cloaked -or [bool]$Window.minimized))
}

function Get-ProbeStoreWindows {
    # The windows of the started app that were not shown before the start: by AppUserModel.ID, by the process, or by the core window inside.
    param([object[]]$Windows, [long[]]$Before, [int]$ProcessId)
    foreach ($window in $Windows) {
        if (-not $window.visible -or $Before -contains [long]$window.hwnd) { continue }
        # A window with no core window has corePid 0, so a process id of 0 must match nothing.
        if ($window.aumid -ieq $script:StoreApp -or ($ProcessId -gt 0 -and ([int]$window.pid -eq $ProcessId -or [int]$window.corePid -eq $ProcessId))) { $window }
    }
}

function Invoke-ProbeStoreStep {
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results)
    Write-Host '  start of the store app'
    $record = [ordered]@{ requested = $script:StoreApp; hresult = $null; windowSeen = $false; windowMs = $null; windowProcess = ''; windowPidIsActivatedPid = $null
        aumidMatches = $null; coreWindowPidIsActivatedPid = $null; window = $null; windows = @(); windowLost = $false; newShownWindows = $null; windowGoneAfterStop = $null }
    $Report.storeApp = $record
    $Run.StoreBefore = [long[]]@(& $Io.Windows | Where-Object { Test-ProbeShownWindow $_ } | ForEach-Object { $_.hwnd })
    $Run.ActivatedAt = & $Io.Time
    $activation = @(& $Io.Activate $script:StoreApp)
    $record.hresult = '0x{0:X8}' -f [int]$activation[0]
    if ([int]$activation[0] -ne 0) { Write-Host "  the app did not start: $($record.hresult)"; return }
    $Run.StorePid = [int]$activation[1]
    $start = & $Io.Now
    $seen = $false
    $shown = @()
    while ($true) {
        $found = @(Get-ProbeStoreWindows -Windows @(& $Io.Windows) -Before $Run.StoreBefore -ProcessId $Run.StorePid)
        # windowMs: the first window that the user can see, else the last look at a cloaked one.
        if ($found.Count -gt 0 -and $shown.Count -eq 0) { $seen = $true; $record.windowMs = (& $Io.Now) - $start }
        # A new frame can be cloaked for a moment, and it can be there before the core window of the app is in it: wait for both, up to the limit.
        $shown = @($found | Where-Object { -not $_.cloaked })
        if (@($shown | Where-Object { $_.className -cne 'ApplicationFrameWindow' -or [int]$_.corePid -ne 0 }).Count -gt 0 -or (& $Io.Now) - $start -ge $script:StoreWindowLimitMs) { break }
        & $Io.Sleep 250
    }
    if (-not $seen) {
        # Tells "no window" from "a window that the probe cannot know as the app's". Only the count: it can be a window of another program.
        $record.newShownWindows = @(& $Io.Windows | Where-Object { (Test-ProbeShownWindow $_) -and $Run.StoreBefore -notcontains [long]$_.hwnd }).Count
        Write-Host '  no window of the app after 15 s'
        return
    }
    & $Io.Sleep $script:SettleMs
    $snapshot = Get-ProbeSnapshot -Io $Io -Run $Run
    $found = @(Get-ProbeStoreWindows -Windows $snapshot.windows -Before $Run.StoreBefore -ProcessId $Run.StorePid)
    if ($found.Count -eq 0) {
        $record.windowLost = $true
        $record.newShownWindows = @($snapshot.windows | Where-Object { (Test-ProbeShownWindow $_) -and $Run.StoreBefore -notcontains [long]$_.hwnd }).Count
        Write-Host '  the window of the app went away before it was read'
        return
    }
    # The best window: the one that has the AppUserModel.ID, then the frame with the core window of the app, and a shown one before a cloaked one.
    $best = $null
    $bestScore = -100
    foreach ($window in $found) {
        $score = 0
        if ($window.aumid -ieq $script:StoreApp) { $score += 4 }
        if ([int]$window.corePid -eq $Run.StorePid) { $score += 2 }
        if ([int]$window.pid -eq $Run.StorePid) { $score += 1 }
        if ($window.cloaked) { $score -= 8 }
        if ($score -gt $bestScore) { $best = $window; $bestScore = $score }
    }
    $process = @($snapshot.processes | Where-Object { [int]$_.ProcessId -eq [int]$best.pid }) | Select-Object -First 1
    $record.windowSeen = $true
    if ($null -ne $process) { $record.windowProcess = Get-ProbeShapedText ($process.Name -replace '\.exe$', '') '^[\w .\-]{1,64}$' }
    $record.windowPidIsActivatedPid = ([int]$best.pid -eq $Run.StorePid)
    $record.aumidMatches = ($best.aumid -ieq $script:StoreApp)
    if ([int]$best.corePid -ne 0) { $record.coreWindowPidIsActivatedPid = ([int]$best.corePid -eq $Run.StorePid) }
    $record.window = ConvertTo-ProbeWindow -Context $Run.Context -Window $best -Snapshot $snapshot
    $record.windows = @($found | ForEach-Object { ConvertTo-ProbeWindow -Context $Run.Context -Window $_ -Snapshot $snapshot })
    $Results['store-app'] = 'PASS'
}

# --- Cleanup. ---

function Stop-ProbeStoreApp {
    # Stops the app only when its process started at the start of the probe, then looks whether its window goes away.
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [System.Collections.Specialized.OrderedDictionary]$Facts)
    if ($Run.StorePid -le 0) { return }
    $Facts.storeAppLeft = $true
    $started = & $Io.Started $Run.StorePid
    $own = $null -ne $started -and $started -ge $Run.ActivatedAt.AddSeconds(-1)
    if ($own) { & $Io.StopId $Run.StorePid }
    elseif ($null -ne $started) { Write-Host 'The store app ran before the probe, so the probe does not stop it. Close it by hand.' }
    $start = & $Io.Now
    while ($true) {
        $left = @(Get-ProbeStoreWindows -Windows @(& $Io.Windows) -Before $Run.StoreBefore -ProcessId $Run.StorePid | Where-Object { Test-ProbeShownWindow $_ })
        $alive = $own -and $null -ne (& $Io.Started $Run.StorePid)
        if (($left.Count -eq 0 -and -not $alive) -or (& $Io.Now) - $start -ge $script:StoreGoneLimitMs) { break }
        & $Io.Sleep 250
    }
    $Facts.storeAppLeft = ($left.Count -gt 0 -or $alive)
    if ($null -ne $Report.storeApp -and $Report.storeApp.windowSeen) { $Report.storeApp.windowGoneAfterStop = ($left.Count -eq 0) }
}

function Stop-ProbeEdge {
    # The tree of the start, then every browser process on the profile of the probe (Edge can detach a process from the tree).
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Facts)
    # By the profile and not by the process: Ctrl+C or an error right after the start can leave an Edge that the run does not know yet.
    if (-not $Run.Profile) { return }
    $Facts.edgeLeft = 1
    if ($null -ne $Run.Edge) { & $Io.Stop $Run.Edge }
    $start = & $Io.Now
    while ($true) {
        $ids = @(Get-ProbeProfileIds -Run $Run -Processes @(& $Io.Processes))
        if ($ids.Count -eq 0 -or (& $Io.Now) - $start -ge $script:GoneLimitMs) { break }
        foreach ($id in $ids) { & $Io.StopId $id }
        & $Io.Sleep 200
    }
    $Facts.edgeLeft = $ids.Count + [int]($null -ne $Run.Edge -and -not $Run.Edge.HasExited)
}

function Remove-ProbeFolder {
    # Removes the temporary folder of the probe. Edge can hold a file for a moment after it ends.
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Facts)
    if (-not $Run.Folder -or -not (Test-Path -LiteralPath $Run.Folder)) { return }
    $Facts.folderRemoved = $false
    if (-not (Test-ProbeOwnFolder -Path $Run.Folder)) { throw 'the folder of the run is not a folder of the probe' }
    $start = & $Io.Now
    while ($true) {
        try { & $Io.RemoveFolder $Run.Folder } catch { Write-Verbose 'a file is still open' }
        if (-not (Test-Path -LiteralPath $Run.Folder) -or (& $Io.Now) - $start -ge $script:GoneLimitMs) { break }
        & $Io.Sleep 500
    }
    $Facts.folderRemoved = -not (Test-Path -LiteralPath $Run.Folder)
    if (-not $Facts.folderRemoved) { Write-Host 'PROBLEM the temporary folder stays: delete %TEMP%\probe-tiles-* by hand.' }
}

function Invoke-ProbeCleanup {
    # Everything that the probe started, in this order. It runs in a finally, so also after an error and after Ctrl+C.
    param([hashtable]$Io, [hashtable]$Run, [System.Collections.Specialized.OrderedDictionary]$Report, [hashtable]$Results)
    Write-Host '  cleanup'
    $facts = [ordered]@{ edgeLeft = 0; storeAppLeft = $false; folderRemoved = $true }
    Invoke-RunCleanup -OnProblem { param($Message) Write-Host ('PROBLEM ' + $Message.Replace($script:TempRoot.TrimEnd('\'), '%TEMP%')) } -Actions @(
        { Stop-ProbeTree -Process $script:HelperProcess },
        { Stop-ProbeStoreApp -Io $Io -Run $Run -Report $Report -Facts $facts },
        { Stop-ProbeEdge -Io $Io -Run $Run -Facts $facts },
        { Remove-ProbeFolder -Io $Io -Run $Run -Facts $facts }
    )
    $Report.cleanup = $facts
    # The facts do not know a child of the helper or of the store app: the line PROBLEM of the stop names it.
    if ($facts.edgeLeft -eq 0 -and -not $facts.storeAppLeft -and $facts.folderRemoved -and -not $script:TreeLeft) { $Results['cleanup'] = 'PASS' }
}

# --- The leak scan and the report. ---

function Get-ProbeLeakKind {
    # '' for a text with no personal value, else the kind of the first one found.
    param([string]$Value, [string[]]$Known)
    if ($Value -match '[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}') { return 'uuid' }
    if ($Value -match '[0-9A-Fa-f]{32,}') { return 'hex' }
    if ($Value -match '[\\/]Users[\\/]') { return 'userPath' }
    if ($Value -match 'file:') { return 'file' }
    if ($Value -match 'http') { return 'http' }
    $rest = [regex]::Replace($Value, '<(?:window|target)-\d+>', ' ')
    foreach ($item in $Known) {
        if ($rest -match ('(?<![\p{L}\p{N}_])' + [regex]::Escape($item) + '(?![\p{L}\p{N}_])')) { return 'known' }
    }
    return ''
}

function Find-ProbeLeaks {
    # The JSON paths of the report whose text holds a personal value.
    param($Node, [string]$Path = '$', [string[]]$Known = @())
    if ($null -eq $Node) { return }
    if ($Node -is [string]) {
        if ((Get-ProbeLeakKind -Value $Node -Known $Known) -ne '') { $Path }
    }
    elseif ($Node -is [System.Collections.IDictionary]) {
        foreach ($key in @($Node.Keys)) { Find-ProbeLeaks -Node $Node[$key] -Path "$Path.$key" -Known $Known }
    }
    elseif ($Node -is [System.Collections.IEnumerable]) {
        $i = 0
        foreach ($item in $Node) { Find-ProbeLeaks -Node $item -Path "$Path[$i]" -Known $Known; $i++ }
    }
}

function ConvertTo-ProbeJson {
    # Windows PowerShell 5.1 writes < > & ' as \u escapes; the markers stay readable.
    param($Report)
    $json = $Report | ConvertTo-Json -Depth 12
    return [regex]::Replace($json, '(?<!\\)((?:\\\\)*)\\u00(3c|3e|26|27)', { param($m) $m.Groups[1].Value + [char][Convert]::ToInt32($m.Groups[2].Value, 16) })
}

# --- The probe. ---

function Stop-ProbeRun {
    # A condition that is not met: a STEP line for every step, no report, exit code 2.
    param([System.Collections.Generic.HashSet[string]]$Ledger, [string]$Reason, [string]$Text)
    Write-Host $Text
    Write-UnfinishedSteps -Steps $Steps -Ledger $Ledger -Reason $Reason
    Write-Host "VERDICT could not run: ${Reason}: $Text"
}

function Invoke-TilesProbe {
    # The whole run. Returns the exit code.
    param([Parameter(Mandatory)][hashtable]$Io, [Parameter(Mandatory)][string]$ReportDir)
    $ledger = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::Ordinal)
    $results = @{}
    foreach ($step in $Steps) { $results[$step] = 'FAIL' }
    $run = @{ Context = New-ProbeContext; NodePath = ''; EdgePath = ''; Folder = ''; Profile = ''; Edge = $null; EdgeStart = $null; Port = 0; Targets = @()
        Opened = @{}; NewWindows = @{}; StorePid = 0; StoreBefore = [long[]]@(); ActivatedAt = $null }
    $script:HelperProcess = $null
    $script:TreeLeft = $false
    $report = $null
    try {
        $identity = & $Io.Identity
        Add-ProbeKnown $run.Context $identity.computer
        Add-ProbeKnown $run.Context $identity.user
        $lock = & $Io.LockWait
        if ($lock) { Stop-ProbeRun $ledger 'lock' $lock; return 2 }
        if (@(& $Io.Running).Count -gt 0) { Stop-ProbeRun $ledger 'busy' 'MediaStation is running. Close it and try again.'; return 2 }
        $run.EdgePath = [string](& $Io.EdgePath)
        if (-not $run.EdgePath) { Stop-ProbeRun $ledger 'no-hardware:edge' 'Microsoft Edge was not found.'; return 2 }
        $run.NodePath = [string](& $Io.NodePath)
        $nodeVersion = ''
        if ($run.NodePath) { $nodeVersion = [string](& $Io.NodeVersion $run.NodePath) }
        if ($nodeVersion -notmatch '^v(\d+)\.' -or [int]$Matches[1] -lt 22) { Stop-ProbeRun $ledger 'no-hardware:node' 'Node 22 or later was not found (node --version).'; return 2 }
        if (@(& $Io.Windows | Where-Object { (Test-ProbeShownWindow $_) -and $_.aumid -ieq $script:StoreApp }).Count -gt 0) {
            Stop-ProbeRun $ledger 'busy' 'The store app is open. Close it and try again.'; return 2
        }
        $report = [ordered]@{ schemaVersion = 1 }
        try {
            $machine = & $Io.Machine
            $report.machine = [ordered]@{ board = Get-ProbeShapedText $machine.board '^[\w /\-().+]{1,64}$'; windows = Get-ProbeShapedText $machine.windows '^\d+\.\d+\.\d+$'; elevated = [bool]$machine.elevated }
            Invoke-ProbeEdgeStep -Io $Io -Run $run -Report $report -Results $results
            if ($run.Port -gt 0) {
                Invoke-ProbeHistoryStep -Io $Io -Run $run -Report $report -Results $results
                Invoke-ProbeOpenStep -Io $Io -Run $run -Report $report -Results $results -Step 'new-tab' -Field 'newTab' -Action 'open-tab'
                Invoke-ProbeOpenStep -Io $Io -Run $run -Report $report -Results $results -Step 'new-window' -Field 'newWindow' -Action 'open-window'
                Invoke-ProbeBoundsStep -Io $Io -Run $run -Report $report -Results $results
                Invoke-ProbeCloseStep -Io $Io -Run $run -Report $report -Results $results
            }
            Invoke-ProbeStoreStep -Io $Io -Run $run -Report $report -Results $results
        }
        catch {
            # Only the type and the line: a message can hold a path.
            Write-Host "PROBLEM $($_.Exception.GetType().Name) (line $($_.InvocationInfo.ScriptLineNumber))"
            $report.error = [ordered]@{ type = $_.Exception.GetType().Name; line = $_.InvocationInfo.ScriptLineNumber }
        }
        finally { Invoke-ProbeCleanup -Io $Io -Run $run -Report $report -Results $results }
    }
    catch {
        Write-Host "PROBLEM $($_.Exception.GetType().Name) (line $($_.InvocationInfo.ScriptLineNumber))"
    }

    $leaks = @()
    if ($null -ne $report) {
        $report.steps = [ordered]@{}
        foreach ($step in $Steps) { $report.steps[$step] = $results[$step] }
        if ($null -ne $Io.BeforeSave) { & $Io.BeforeSave $report }
        $leaks = @(Find-ProbeLeaks -Node $report -Known @($run.Context.Known))
        foreach ($leak in $leaks) { Write-Host "PROBLEM leak at $leak" }
    }
    $path = ''
    if ($null -ne $report -and $leaks.Count -eq 0) {
        try {
            [void](New-Item -ItemType Directory -Path $ReportDir -Force -ErrorAction Stop)
            $file = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath((Join-Path $ReportDir 'tiles-probe-report.json'))
            [System.IO.File]::WriteAllText($file, (ConvertTo-ProbeJson $report), (New-Object System.Text.UTF8Encoding($false)))
            $path = $file
        }
        catch { Write-Host "PROBLEM the report cannot be written ($($_.Exception.GetType().Name)). Pass -OutDir with a folder that you can write to." }
    }
    foreach ($step in $Steps) { Write-StepResult -Id $step -Result $results[$step] -Ledger $ledger }
    if ($leaks.Count -gt 0) { Write-Host 'VERDICT the report is not written: it would hold personal data. Report this to the team.'; return 1 }
    if ($path.Length -eq 0) { Write-Host 'VERDICT no report.'; return 1 }
    $failed = @($Steps | Where-Object { $results[$_] -ne 'PASS' })
    if ($failed.Count -gt 0) { Write-Host "VERDICT steps not measured: $($failed -join ', '). Report: $path"; return 1 }
    Write-Host "VERDICT all facts measured. Report: $path"
    return 0
}

# --- Self-test. ---

function Add-ProbeCase {
    param([string]$Name, [bool]$Ok, [string]$Detail = '')
    $script:caseCount++
    if ($Ok) { Write-CaseResult -Name $Name -Result PASS -Ledger $script:caseLedger }
    else { $script:caseFailed++; Write-CaseResult -Name $Name -Result FAIL -Detail $Detail -Ledger $script:caseLedger }
}

function Get-ProbeForbiddenUses {
    # A read of the title of a window or of a target, or the service profile of MediaStation, in the syntax tree of a script.
    param([System.Management.Automation.Language.Ast]$Ast)
    # Written in two parts, so this list is not a use of the words.
    $words = @(('GetWindow' + 'Text'), ('MainWindow' + 'Title'), ('WM_GET' + 'TEXT'), ('openService' + 'Profile'), ('profiles' + '\'), ('profiles' + '/'))
    foreach ($node in $Ast.FindAll({ $true }, $true)) {
        $text = $null
        if ($node -is [System.Management.Automation.Language.StringConstantExpressionAst] -or $node -is [System.Management.Automation.Language.ExpandableStringExpressionAst]) { $text = $node.Value }
        $found = $false
        if ($null -ne $text) { $found = @($words | Where-Object { $text.IndexOf($_, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count -gt 0 }
        if ($node -is [System.Management.Automation.Language.MemberExpressionAst] -and $node.Member -is [System.Management.Automation.Language.StringConstantExpressionAst]) {
            $found = $found -or @('title', ('MainWindow' + 'Title')) -contains $node.Member.Value
        }
        if ($found) { '{0}: {1}' -f $node.Extent.StartLineNumber, ($node.Extent.Text -split "`n")[0] }
    }
}

function Get-ProbeStepLines {
    # The eight STEP lines with one result; -Fail names the steps that have FAIL.
    param([string]$Result = 'PASS', [string[]]$Fail = @())
    return (@($Steps | ForEach-Object { if ($Fail -contains $_) { "STEP $_ FAIL" } else { "STEP $_ $Result" } }) -join '; ')
}

function New-ProbeFake {
    # The state of one fake run, from the fixture. -Change replaces parts of it.
    param([hashtable]$Change = @{})
    $data = $script:Fixture
    $script:Fake = @{
        Now = 0; State = 'started'; Lock = ''; Running = @(); EdgePath = 'X:\fake\msedge.exe'; NodePath = 'X:\fake\node.exe'; NodeVersion = [string]$data.nodeVersion
        OpenBefore = $false; PortLines = @('51234', '/devtools/browser/x'); Silent = @(); Stuck = @(); Errors = @{}; Activation = @(0, [int]$data.storePid)
        StoreShown = $true; StoreAge = 0; StoreActive = $false; Profile = ''; Arguments = @(); BeforeSave = $null; OnHelper = $null
        NoPage = @(); NoAnswer = @(); Hung = @(); Dialog = $false; LateMs = 0; LateUntil = 0; StoreSince = $null
        Processes = New-Object System.Collections.Generic.List[object]
        HelperCalls = New-Object System.Collections.Generic.List[string]
        Activated = New-Object System.Collections.Generic.List[string]
        Stopped = New-Object System.Collections.Generic.List[int]
        Starts = 0
    }
    foreach ($key in $Change.Keys) { $script:Fake[$key] = $Change[$key] }
}

function Add-ProbeFakeProcess {
    param($Template, [datetime]$Created)
    $script:Fake.Processes.Add([pscustomobject]@{ ProcessId = [int]$Template.ProcessId; ParentProcessId = [int]$Template.ParentProcessId; Name = [string]$Template.Name
            CommandLine = ([string]$Template.CommandLine).Replace('<profile>', $script:Fake.Profile); CreationDate = $Created })
}

function Remove-ProbeFakeProcess {
    param([int[]]$Ids)
    for ($i = $script:Fake.Processes.Count - 1; $i -ge 0; $i--) { if ($Ids -contains $script:Fake.Processes[$i].ProcessId) { $script:Fake.Processes.RemoveAt($i) } }
}

function Invoke-ProbeFakeHelper {
    # The helper on the fixture: an action moves the fake browser to its next state, `targets` gives the pages of the state.
    param([string]$Action, [string]$Page)
    $script:Fake.HelperCalls.Add(("$Action $Page").Trim())
    if ($null -ne $script:Fake.OnHelper) { & $script:Fake.OnHelper $Action }
    if ($script:Fake.Silent -contains $Action) { return @{ exit = 1; text = '{"ok":false,"error":"no connection"}' } }
    if ($script:Fake.Hung -contains $Action) { return @{ exit = $null; text = '' } }
    if ($Action -eq 'targets') {
        $pages = @($script:Fixture.states.($script:Fake.State).targets)
        # A page that Edge opens by itself at the same time as the new tab.
        if ($script:Fake.Dialog -and $script:Fake.HelperCalls -contains 'open-tab') { $pages = @([pscustomobject]@{ targetId = 'DDDD0004'; type = 'page'; page = 'edge' }) + $pages }
        # A new page is in the list before its address: about:blank first.
        if ($script:Fake.Now -lt $script:Fake.LateUntil) { $pages = @($pages | ForEach-Object { $copy = $_.PSObject.Copy(); if ($copy.page -ceq 'new-tab') { $copy.page = 'blank' }; $copy }) }
        $answer = @{ action = 'targets'; ok = $true; targets = $pages }
        return @{ exit = 0; text = ($answer | ConvertTo-Json -Depth 8 -Compress) }
    }
    $key = $Action
    if ($Action -eq 'close') { $key = "close:$Page" }
    $spec = $script:Fixture.actions.$key
    if ($script:Fake.NoPage -contains $Action) { return @{ exit = 0; text = (@{ action = $Action; ok = $false; noPage = $true; error = 'no page for this action' } | ConvertTo-Json -Compress) } }
    if ($script:Fake.NoAnswer -contains $Action) { return @{ exit = 0; text = (@{ action = $Action; ok = $false; noAnswer = $true; error = 'cdp timeout: X' } | ConvertTo-Json -Compress) } }
    if ($Action -eq 'open-tab' -and $script:Fake.LateMs -gt 0) { $script:Fake.LateUntil = $script:Fake.Now + $script:Fake.LateMs }
    if ($script:Fake.Errors.ContainsKey($Action)) { return @{ exit = 0; text = (@{ action = $Action; ok = $false; error = $script:Fake.Errors[$Action] } | ConvertTo-Json -Compress) } }
    if ($script:Fake.Stuck -notcontains $Action) { $script:Fake.State = [string]$spec.state }
    return @{ exit = 0; text = ($spec.answer | ConvertTo-Json -Depth 8 -Compress) }
}

function Get-ProbeFakeWindows {
    $names = @($script:Fixture.states.($script:Fake.State).windows)
    if ($script:Fake.StoreActive -and $script:Fake.StoreShown) { $names += @($script:Fixture.storeWindows) }
    $windows = @($names | ForEach-Object { $script:Fixture.windows.$_ })
    if ($script:Fake.OpenBefore) { $windows += @($script:Fixture.windows.frame) }
    return $windows
}

function New-ProbeFakeIo {
    return @{
        Identity     = { @{ computer = [string]$script:Fixture.identity.computer; user = [string]$script:Fixture.identity.user } }
        Machine      = { @{ board = [string]$script:Fixture.machine.board; windows = [string]$script:Fixture.machine.windows; elevated = $true } }
        LockWait     = { return $script:Fake.Lock }
        Running      = { return $script:Fake.Running }
        EdgePath     = { return $script:Fake.EdgePath }
        FileVersion  = { return [string]$script:Fixture.edgeVersion }
        NodePath     = { return $script:Fake.NodePath }
        NodeVersion  = { return $script:Fake.NodeVersion }
        Windows      = { Get-ProbeFakeWindows }
        Processes    = { return $script:Fake.Processes.ToArray() }
        StartEdge    = {
            param($Exe, $Arguments)
            $script:Fake.Starts++
            $script:Fake.Arguments = @($Arguments)
            $script:Fake.Profile = ([string]$Arguments[0]) -replace '^--user-data-dir=', ''
            foreach ($template in $script:Fixture.processes) { Add-ProbeFakeProcess -Template $template -Created ([datetime]::Now) }
            return [pscustomobject]@{ Id = [int]$script:Fixture.edgePid; HasExited = $false }
        }
        PortFile     = { return $script:Fake.PortLines }
        Helper       = { param($NodePath, $Port, $Action, $Page, $WorkDir) Invoke-ProbeFakeHelper -Action $Action -Page $Page }
        Activate     = {
            param($Aumid)
            $script:Fake.Activated.Add($Aumid)
            if ($script:Fake.Activation[0] -eq 0) {
                $script:Fake.StoreActive = $true
                $script:Fake.StoreSince = $script:Fake.Now
                Add-ProbeFakeProcess -Template $script:Fixture.storeProcess -Created ([datetime]::Now.AddSeconds(-$script:Fake.StoreAge))
            }
            return $script:Fake.Activation
        }
        Started      = { param($Id) @($script:Fake.Processes | Where-Object { $_.ProcessId -eq $Id }) | ForEach-Object { $_.CreationDate } | Select-Object -First 1 }
        Stop         = { param($Process) $Process.HasExited = $true; Remove-ProbeFakeProcess -Ids @([int]$script:Fixture.edgePid, 900002) }
        StopId       = {
            param($Id)
            $script:Fake.Stopped.Add([int]$Id)
            Remove-ProbeFakeProcess -Ids @([int]$Id)
            if ($Id -eq [int]$script:Fixture.storePid) { $script:Fake.StoreActive = $false }
        }
        RemoveFolder = { param($Path) Remove-Item -LiteralPath $Path -Recurse -Force }
        Time         = { [datetime]::Now }
        Now          = { $script:Fake.Now }
        Sleep        = { param($Milliseconds) $script:Fake.Now += $Milliseconds }
        BeforeSave   = $script:Fake.BeforeSave
    }
}

function Invoke-ProbeFakeRun {
    # One whole run on the fixture: exit code, console lines and the report file. -Replace replaces entries of the fake machine.
    param([hashtable]$Change = @{}, [hashtable]$Replace = @{})
    New-ProbeFake -Change $Change
    $folder = Join-Path $script:TestTemp ('out ' + [Guid]::NewGuid().ToString('N'))
    $io = New-ProbeFakeIo
    foreach ($key in $Replace.Keys) { $io[$key] = $Replace[$key] }
    $captured = @(& { Invoke-TilesProbe -Io $io -ReportDir $folder } 6>&1)
    $path = Join-Path $folder 'tiles-probe-report.json'
    $text = $null
    $report = $null
    if (Test-Path -LiteralPath $path) { $text = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8); $report = $text | ConvertFrom-Json }
    $lines = @($captured | Where-Object { $_ -is [System.Management.Automation.InformationRecord] } | ForEach-Object { [string]$_.MessageData })
    return @{ code = @($captured | Where-Object { $_ -is [int] })[-1]; lines = $lines; text = $text; report = $report; stepLines = (@($lines | Where-Object { $_ -like 'STEP *' }) -join '; ') }
}

function Get-ProbeLeftFolders {
    return @(Get-ChildItem -LiteralPath $script:TempRoot -Directory -Filter 'probe-tiles-*' -ErrorAction SilentlyContinue)
}

function Invoke-ProbeSelfTestRuns {
    $data = $script:Fixture
    $run = Invoke-ProbeFakeRun
    Add-ProbeCase 'full-run-eight-pass-exit-0' ($run.code -eq 0 -and $run.stepLines -ceq (Get-ProbeStepLines) -and (Get-ProbeLeftFolders).Count -eq 0) "code $($run.code), $($run.stepLines); $($run.lines -join ' / ')"
    $report = $run.report
    $parts = @('schemaVersion', 'machine', 'edge', 'afterStart', 'openStart', 'history', 'newTab', 'newWindow', 'bounds', 'closeWindow', 'storeApp', 'cleanup', 'steps')
    $missing = @($parts | Where-Object { $null -eq $report -or $null -eq $report.PSObject.Properties[$_] })
    Add-ProbeCase 'full-run-report-has-all-parts' ($missing.Count -eq 0) "missing [$($missing -join ', ')]"
    Add-ProbeCase 'full-run-says-that-the-console-was-elevated' ($report.machine.elevated -eq $true) ($report.machine | ConvertTo-Json -Compress)
    $back = $report.history.back
    Add-ProbeCase 'full-run-history-facts' (($back.before.entries -join ',') -ceq 'blank,start,second' -and $back.before.index -eq 2 -and $back.atFirstPage -eq $false -and $report.history.goSecond.targets[0].page -ceq 'second' -and ($report.openStart.targets[0].history.entries -join ',') -ceq 'blank,start') ($report.history | ConvertTo-Json -Compress -Depth 8)
    Add-ProbeCase 'full-run-new-page-facts' ($report.newTab.opened -eq $true -and $report.newWindow.opened -eq $true -and $report.newWindow.openMs -eq 0 -and $report.newWindow.returnedWindow -eq $true -and @($report.newWindow.windows).Count -eq 2) ($report.newWindow | ConvertTo-Json -Compress -Depth 8)
    Add-ProbeCase 'full-run-bounds-and-close-facts' ($report.bounds.page -ceq 'new-window' -and $report.bounds.before -ceq 'normal' -and $report.bounds.after -ceq 'fullscreen' -and $report.bounds.coversMonitor -eq $true -and @($report.closeWindow).Count -eq 2 -and $report.closeWindow[0].closed -eq $true -and $report.closeWindow[0].foreground -ceq $report.afterStart.windows[0].id) ($report.closeWindow | ConvertTo-Json -Compress -Depth 8)
    $store = $report.storeApp
    Add-ProbeCase 'full-run-store-app-facts' ($store.requested -ceq $script:StoreApp -and $store.hresult -ceq '0x00000000' -and $store.windowSeen -and $store.windowProcess -ceq 'ApplicationFrameHost' -and $store.windowPidIsActivatedPid -eq $false -and $store.aumidMatches -eq $true -and $store.coreWindowPidIsActivatedPid -eq $true -and $store.windowGoneAfterStop -eq $true -and $store.window.aumid -ceq $script:StoreApp) ($store | ConvertTo-Json -Compress -Depth 8)
    Add-ProbeCase 'full-run-cleanup-facts' ($report.cleanup.edgeLeft -eq 0 -and $report.cleanup.storeAppLeft -eq $false -and $report.cleanup.folderRemoved -eq $true -and $script:Fake.Stopped -contains 900003 -and $script:Fake.Stopped -contains [int]$data.storePid -and $script:Fake.Stopped -notcontains 930001) "stopped [$($script:Fake.Stopped -join ', ')], $($report.cleanup | ConvertTo-Json -Compress)"

    $personal = @([string]$data.identity.computer, [string]$data.identity.user, 'zenon', 'Users', 'file:', 'http', 'bank.example', 'secret', 'ForeignClass', 'Foreign.', 'konto', 'AAAA0001', 'CCCC0003', 'probe-tiles-')
    $found = @($personal | Where-Object { $null -eq $run.text -or $run.text.IndexOf($_, [System.StringComparison]::OrdinalIgnoreCase) -ge 0 })
    Add-ProbeCase 'personal-data-is-not-in-the-report' ($found.Count -eq 0) ('found: ' + ($found -join ', '))
    $ids = @($report.newWindow.targets | ForEach-Object { $_.id })
    Add-ProbeCase 'markers-are-the-same-in-the-whole-report' ($ids.Count -eq 3 -and $ids[0] -ceq $report.afterStart.targets[0].id -and $ids[0] -cmatch '^<target-\d+>$' -and $report.afterStart.windows[0].id -cmatch '^<window-\d+>$' -and $report.newWindow.windows[0].id -ceq $report.afterStart.windows[0].id -and $report.newWindow.windows[0].aumid -cmatch '^<other:len=\d+>$' -and $run.text.Contains('"<target-1>"')) ($ids -join ' ')

    $computer = [string]$data.identity.computer
    $run = Invoke-ProbeFakeRun -Change @{ BeforeSave = { param($Report) $Report.machine.board = 'board of ' + $script:Fixture.identity.computer } }
    $problems = @($run.lines | Where-Object { $_ -like 'PROBLEM*' })
    Add-ProbeCase 'leak-writes-no-report' ($run.code -eq 1 -and $null -eq $run.text -and $problems.Count -eq 1 -and $problems[0] -ceq 'PROBLEM leak at $.machine.board' -and -not $problems[0].Contains($computer)) "code $($run.code), problems [$($problems -join ' | ')]"
    $run = Invoke-ProbeFakeRun -Change @{ BeforeSave = { param($Report) $Report.machine.board = 'board of ' + $script:Fixture.identity.user } }
    $problems = @($run.lines | Where-Object { $_ -like 'PROBLEM*' })
    Add-ProbeCase 'user-name-blocks-the-report' ($run.code -eq 1 -and $null -eq $run.text -and $problems.Count -eq 1 -and $problems[0] -ceq 'PROBLEM leak at $.machine.board') "code $($run.code), problems [$($problems -join ' | ')]"
    $planted = [ordered]@{ a = 'ABCDEF01-2345-6789-ABCD-EF0123456789'; b = ('a1' * 16); c = 'D:\Users\someone'; d = 'x /Users/y'; e = 'file:///c:/x'; f = 'see http'; g = 'on PROBE-PC-7 now'; h = 'PROBE-PC-70'; i = @('clean', '<window-1>', '<target-2>') }
    $leaks = @(Find-ProbeLeaks -Node $planted -Known @('PROBE-PC-7', 'window', 'target'))
    Add-ProbeCase 'leak-scan-finds-every-kind' (($leaks -join ' ') -ceq '$.a $.b $.c $.d $.e $.f $.g') ($leaks -join ' ')
}

function Invoke-ProbeSelfTestFacts {
    # Failed commands, pages and apps that do not appear, and the conditions.
    $run = Invoke-ProbeFakeRun -Change @{ Errors = @{ bounds = 'Browser window not found' } }
    Add-ProbeCase 'command-that-fails-is-a-fact' ($run.code -eq 0 -and $run.stepLines -ceq (Get-ProbeStepLines) -and $run.report.bounds.ok -eq $false -and $run.report.bounds.error -ceq 'Browser window not found' -and $run.report.bounds.after -ceq 'normal' -and $run.report.bounds.coversMonitor -eq $false -and @($run.report.closeWindow).Count -eq 2) "code $($run.code), $($run.report.bounds | ConvertTo-Json -Compress -Depth 8)"
    $run = Invoke-ProbeFakeRun -Change @{ Errors = @{ bounds = 'cannot open C:\Users\zenon.testowy\x' } }
    Add-ProbeCase 'error-text-with-a-path-is-only-its-shape' ($run.code -eq 0 -and $run.report.bounds.error -cmatch '^<other:len=\d+>$') "code $($run.code), $($run.report.bounds.error)"

    $run = Invoke-ProbeFakeRun -Change @{ Stuck = @('open-window') }
    $window = $run.report.newWindow
    Add-ProbeCase 'new-window-that-does-not-appear' ($run.code -eq 0 -and $run.stepLines -ceq (Get-ProbeStepLines) -and $window.opened -eq $false -and $null -eq $window.openMs -and $null -eq $window.listChangedMs -and $run.report.bounds.page -ceq 'new-tab' -and @($run.report.closeWindow).Count -eq 1 -and $script:Fake.Now -ge 5000) "code $($run.code), $($run.stepLines), page $($run.report.bounds.page)"
    $run = Invoke-ProbeFakeRun -Change @{ Stuck = @('open-tab', 'open-window') }
    Add-ProbeCase 'no-new-page-fails-bounds-and-close' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'bounds', 'close-window') -and $null -eq $run.report.bounds.page) "code $($run.code), $($run.stepLines)"
    $run = Invoke-ProbeFakeRun -Change @{ Silent = @('back') }
    Add-ProbeCase 'helper-that-does-not-answer-fails-the-step' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'history') -and $run.report.history.back.answered -eq $false -and $run.report.history.back.error -ceq 'exit 1: no connection') "code $($run.code), $($run.stepLines), $($run.report.history.back.error)"
    $run = Invoke-ProbeFakeRun -Change @{ Silent = @('targets') }
    Add-ProbeCase 'targets-with-no-answer-are-null' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'edge', 'history', 'new-tab', 'new-window', 'bounds', 'close-window') -and $null -eq $run.report.afterStart.targets -and $run.text -match '"targets":\s+null') "code $($run.code), $($run.stepLines)"

    $run = Invoke-ProbeFakeRun -Change @{ Errors = @{ 'open-start' = 'net::ERR_FILE_NOT_FOUND' } }
    Add-ProbeCase 'test-page-that-does-not-open-fails-edge' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'edge') -and $run.report.openStart.ok -eq $false) "code $($run.code), $($run.stepLines)"
    $run = Invoke-ProbeFakeRun -Change @{ Errors = @{ 'go-second' = 'Uncaught' } }
    Add-ProbeCase 'second-page-that-does-not-open-fails-history' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'history')) "code $($run.code), $($run.stepLines)"
    $run = Invoke-ProbeFakeRun -Change @{ NoPage = @('back', 'open-tab') }
    Add-ProbeCase 'command-with-no-page-fails-the-step' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'history', 'new-tab') -and $run.report.newTab.opened -eq $false) "code $($run.code), $($run.stepLines)"
    $run = Invoke-ProbeFakeRun -Change @{ NoAnswer = @('bounds') }
    Add-ProbeCase 'command-with-no-answer-fails-the-step' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'bounds') -and $run.report.bounds.error -ceq 'cdp timeout: X') "code $($run.code), $($run.stepLines), $($run.report.bounds.error)"
    $run = Invoke-ProbeFakeRun -Change @{ Hung = @('back') }
    Add-ProbeCase 'helper-that-hangs-fails-the-step' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'history') -and $run.report.history.back.error -ceq 'timeout') "code $($run.code), $($run.stepLines), $($run.report.history.back.error)"
    $run = Invoke-ProbeFakeRun -Change @{ Stuck = @('open-start') }
    Add-ProbeCase 'start-page-that-is-not-in-the-list-fails-edge' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'edge') -and $run.report.openStart.ok -eq $true) "code $($run.code), $($run.stepLines)"
    # The new tab is in the list as about:blank for 2 s, longer than the settle time.
    $run = Invoke-ProbeFakeRun -Change @{ LateMs = 2000 }
    Add-ProbeCase 'page-with-a-late-address-is-the-opened-page' ($run.code -eq 0 -and $run.report.newTab.opened -eq $true -and $run.report.newTab.listChangedMs -eq 0 -and $run.report.newTab.openMs -ge 2000 -and @($run.report.closeWindow).Count -eq 2) "code $($run.code), $($run.report.newTab | ConvertTo-Json -Compress -Depth 8)"
    $target = ConvertTo-ProbeTarget -Context (New-ProbeContext) -Target ([pscustomobject]@{ targetId = 'T'; type = 'page'; page = 'start'; windowError = 'Browser window not found'; historyError = 'no C:\x' })
    Add-ProbeCase 'target-keeps-its-errors' ($target.windowError -ceq 'Browser window not found' -and $target.historyError -cmatch '^<other:len=\d+>$') ($target | ConvertTo-Json -Compress)
    $run = Invoke-ProbeFakeRun -Change @{ Stuck = @('open-tab'); Dialog = $true }
    Add-ProbeCase 'other-new-page-is-not-the-opened-page' ($run.report.newTab.opened -eq $false -and @($run.report.newTab.targets | Where-Object { $_.page -ceq 'edge' }).Count -eq 1) ($run.report.newTab | ConvertTo-Json -Compress -Depth 8)
    $run = Invoke-ProbeFakeRun -Replace @{ Windows = { Get-ProbeFakeWindows | Where-Object { $_.hwnd -ne 103 } } }
    Add-ProbeCase 'new-window-with-no-new-handle-has-no-cover-fact' ($run.code -eq 0 -and $run.report.newWindow.opened -eq $true -and $run.report.bounds.page -ceq 'new-window' -and $null -eq $run.report.bounds.coversMonitor) "code $($run.code), $($run.report.bounds | ConvertTo-Json -Compress -Depth 8)"
    $run = Invoke-ProbeFakeRun -Change @{ PortLines = @() }
    Add-ProbeCase 'edge-without-a-port' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'edge', 'history', 'new-tab', 'new-window', 'bounds', 'close-window') -and $null -eq $run.report.edge.portMs -and $script:Fake.Now -ge 30000 -and $script:Fake.HelperCalls.Count -eq 0 -and $run.report.cleanup.edgeLeft -eq 0) "code $($run.code), $($run.stepLines)"

    $run = Invoke-ProbeFakeRun -Change @{ Activation = @(-2144927148, 0) }
    Add-ProbeCase 'store-app-that-does-not-start' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'store-app') -and $run.report.storeApp.hresult -ceq '0x80270254' -and $run.report.storeApp.windowSeen -eq $false) "code $($run.code), $($run.stepLines), $($run.report.storeApp.hresult)"
    $run = Invoke-ProbeFakeRun -Change @{ StoreShown = $false }
    Add-ProbeCase 'store-app-window-never-seen' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'store-app') -and $run.report.storeApp.windowSeen -eq $false -and $script:Fake.Now -ge 15000 -and $script:Fake.Stopped -contains [int]$script:Fixture.storePid -and $run.report.storeApp.newShownWindows -eq 0) "code $($run.code), $($run.stepLines)"
    # A window that appears with the start and has neither the AppUserModel.ID nor the process of the app.
    $run = Invoke-ProbeFakeRun -Change @{ StoreShown = $false } -Replace @{ Windows = {
            Get-ProbeFakeWindows
            if ($script:Fake.StoreActive) { $other = $script:Fixture.windows.foreign.PSObject.Copy(); $other.hwnd = 999; $other }
        } }
    Add-ProbeCase 'store-window-that-is-not-known-is-counted' ($run.code -eq 1 -and $run.report.storeApp.windowSeen -eq $false -and $run.report.storeApp.newShownWindows -eq 1 -and -not $run.text.Contains('ForeignClass')) ($run.report.storeApp | ConvertTo-Json -Compress -Depth 8)
    # An activation with no process id must not take a window that has no core window (corePid 0) for the app.
    $run = Invoke-ProbeFakeRun -Change @{ StoreShown = $false; Activation = @(0, 0) } -Replace @{ Windows = {
            Get-ProbeFakeWindows
            if ($script:Fake.StoreActive) { $other = $script:Fixture.windows.foreign.PSObject.Copy(); $other.hwnd = 999; $other }
        } }
    Add-ProbeCase 'activation-with-no-process-id-takes-no-foreign-window' ($run.report.storeApp.windowSeen -eq $false -and $run.report.storeApp.newShownWindows -eq 1 -and -not $run.text.Contains('ForeignClass')) ($run.report.storeApp | ConvertTo-Json -Compress -Depth 8)
    # The answer that AD-31 needs most: the frame is there, but it has no AppUserModel.ID.
    $run = Invoke-ProbeFakeRun -Replace @{ Windows = { Get-ProbeFakeWindows | ForEach-Object { $copy = $_.PSObject.Copy(); if ($copy.hwnd -eq 201) { $copy.aumid = '' }; $copy } } }
    $store = $run.report.storeApp
    Add-ProbeCase 'store-frame-without-the-id-is-found' ($run.code -eq 0 -and $store.windowProcess -ceq 'ApplicationFrameHost' -and $store.aumidMatches -eq $false -and $store.coreWindowPidIsActivatedPid -eq $true) "code $($run.code), $($store | ConvertTo-Json -Compress -Depth 8)"
    # A slow start: only the cloaked core window, then the frame without it, then the whole app.
    $run = Invoke-ProbeFakeRun -Replace @{ Windows = {
            $age = $script:Fake.Now - [int]$script:Fake.StoreSince
            Get-ProbeFakeWindows | Where-Object { $_.hwnd -ne 201 -or $age -ge 2000 } | ForEach-Object { $copy = $_.PSObject.Copy(); if ($copy.hwnd -eq 201 -and $age -lt 4000) { $copy.corePid = 0 }; $copy }
        } }
    $store = $run.report.storeApp
    Add-ProbeCase 'store-app-that-starts-slowly-is-measured-whole' ($run.code -eq 0 -and $store.windowProcess -ceq 'ApplicationFrameHost' -and $store.window.cloaked -eq $false -and $store.aumidMatches -eq $true -and $store.coreWindowPidIsActivatedPid -eq $true -and $store.windowMs -ge 2000 -and $store.windowMs -lt 4000) "code $($run.code), $($store | ConvertTo-Json -Compress -Depth 8)"
    $run = Invoke-ProbeFakeRun -Replace @{ Windows = { if ($script:Fake.StoreActive -and $script:Fake.Now - $script:Fake.StoreSince -ge 1000) { $script:Fake.StoreShown = $false }; Get-ProbeFakeWindows } }
    Add-ProbeCase 'store-window-that-goes-away-is-lost' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'store-app') -and $run.report.storeApp.windowLost -eq $true -and $run.report.storeApp.newShownWindows -eq 0) "code $($run.code), $($run.report.storeApp | ConvertTo-Json -Compress -Depth 8)"
    # Edge runs, but the start did not give its process back.
    $run = Invoke-ProbeFakeRun -Replace @{ StartEdge = {
            param($Exe, $Arguments)
            $script:Fake.Profile = ([string]$Arguments[0]) -replace '^--user-data-dir=', ''
            foreach ($template in $script:Fixture.processes) { Add-ProbeFakeProcess -Template $template -Created ([datetime]::Now) }
            throw 'planted error'
        } }
    Add-ProbeCase 'edge-that-the-run-does-not-know-is-stopped' ($run.code -eq 1 -and $run.report.cleanup.edgeLeft -eq 0 -and $script:Fake.Stopped -contains 900001 -and $script:Fake.Stopped -contains 900003 -and $script:Fake.Stopped -notcontains 930001) "code $($run.code), stopped [$($script:Fake.Stopped -join ', ')]"
    $named = @{ hwnd = 1; pid = 1; className = 'Host{ABCDEF01-2345-6789-ABCD-EF0123456789}'; rect = @(0, 0, 1, 1); monitor = @(0, 0, 9, 9); aumid = '' }
    $class = (ConvertTo-ProbeWindow -Context (New-ProbeContext) -Window $named -Snapshot @{ tree = @(); profile = @() }).class
    Add-ProbeCase 'window-class-with-a-guid-is-only-its-shape' ($class -cmatch '^<other:len=\d+>$') $class

    $run = Invoke-ProbeFakeRun -Change @{ StoreAge = 3600 }
    Add-ProbeCase 'store-app-process-of-before-is-not-stopped' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'cleanup') -and $run.report.cleanup.storeAppLeft -eq $true -and $script:Fake.Stopped -notcontains [int]$script:Fixture.storePid -and $run.report.storeApp.windowGoneAfterStop -eq $false) "code $($run.code), $($run.stepLines), stopped [$($script:Fake.Stopped -join ', ')]"

    $conditions = @(
        @{ name = 'no-edge'; change = @{ EdgePath = '' }; step = 'NOT-APPLICABLE no-hardware:edge'; console = 'Edge was not found' },
        @{ name = 'no-node'; change = @{ NodePath = '' }; step = 'NOT-APPLICABLE no-hardware:node'; console = 'Node 22 or later' },
        @{ name = 'old-node'; change = @{ NodeVersion = 'v21.9.0' }; step = 'NOT-APPLICABLE no-hardware:node'; console = 'Node 22 or later' },
        @{ name = 'mediastation-runs'; change = @{ Running = @('MediaStation') }; step = 'COULD-NOT-RUN busy'; console = 'MediaStation is running' },
        @{ name = 'store-app-open'; change = @{ OpenBefore = $true }; step = 'COULD-NOT-RUN busy'; console = 'The store app is open' },
        @{ name = 'lock'; change = @{ Lock = 'foreground.lock still held after 240 minutes' }; step = 'COULD-NOT-RUN lock'; console = 'foreground.lock still held' }
    )
    foreach ($condition in $conditions) {
        $run = Invoke-ProbeFakeRun -Change $condition.change
        $said = @($run.lines | Where-Object { $_.Contains($condition.console) })
        Add-ProbeCase "condition-$($condition.name)-could-not-run" ($run.code -eq 2 -and $null -eq $run.text -and $run.stepLines -ceq (Get-ProbeStepLines $condition.step) -and $said.Count -ge 1 -and $script:Fake.Starts -eq 0 -and $script:Fake.Activated.Count -eq 0 -and (Get-ProbeLeftFolders).Count -eq 0) "code $($run.code), $($run.lines -join ' / ')"
    }

    $run = Invoke-ProbeFakeRun
    $expected = @(Get-CheckBrowserArguments -ProfileDir $script:Fake.Profile -Port 0)
    $folder = Split-Path -Parent $script:Fake.Profile
    Add-ProbeCase 'edge-arguments-are-the-product-arguments' (($script:Fake.Arguments -join '|') -ceq ($expected -join '|') -and $expected -ccontains '--remote-debugging-port=0' -and (Split-Path -Leaf $script:Fake.Profile) -ceq 'profile' -and (Split-Path -Parent $folder) -ieq $script:TempRoot -and (Split-Path -Leaf $folder) -cmatch '^probe-tiles-[0-9a-f]{32}$' -and $script:Fake.Profile.Contains(' ')) ($script:Fake.Arguments -join ' ')
}

# --- Self-test on real processes with no window: a stand-in of Edge that starts a child. ---

function Start-ProbeStandIn {
    # wscript.exe has no console and shows no window. Returns the process once its child runs.
    $wscript = Join-Path $env:SystemRoot 'System32\wscript.exe'
    $parent = Join-Path $script:TestTemp 'parent.js'
    $child = Join-Path $script:TestTemp 'child.js'
    [System.IO.File]::WriteAllText($child, 'WScript.Sleep(60000);')
    [System.IO.File]::WriteAllText($parent, "new ActiveXObject('WScript.Shell').Run('wscript.exe //B //Nologo `"$($child.Replace('\', '\\'))`"', 0, false); WScript.Sleep(60000);")
    $process = Start-ProbeProcess -FilePath $wscript -Arguments @('//B', '//Nologo', $parent)
    $ids = @()
    for ($i = 0; $i -lt 100 -and $ids.Count -eq 0; $i++) {
        Start-Sleep -Milliseconds 100
        # As in Get-ProbeTreeIdsFrom: a process that started before the parent only has its pid as the pid of its own, old parent.
        $ids = @(Get-CimInstance Win32_Process -Filter "ParentProcessId = $($process.Id)" | Where-Object { $_.CreationDate -ge $process.StartTime.AddSeconds(-1) } | ForEach-Object { [int]$_.ProcessId })
    }
    $script:StandInIds = @($process.Id) + $ids
    return $process
}

function Get-ProbeAlive {
    # The ids that still run after up to 5 s.
    param([int[]]$Ids)
    $left = @($Ids)
    for ($i = 0; $i -lt 50 -and $left.Count -gt 0; $i++) {
        $left = @($left | Where-Object { $null -ne (Get-Process -Id $_ -ErrorAction SilentlyContinue) })
        if ($left.Count -gt 0) { Start-Sleep -Milliseconds 100 }
    }
    return $left
}

function Get-ProbeLeftText {
    # The processes of the stand-in that are left, for the detail of a failed case. The first id of -Started is the parent.
    param([int[]]$Started, [int[]]$Left)
    return (@($Left | ForEach-Object {
                $role = 'child'
                if ($Started.Count -gt 0 -and $_ -eq $Started[0]) { $role = 'parent' }
                '{0} {1} {2}' -f $role, (Get-Process -Id $_ -ErrorAction SilentlyContinue).ProcessName, $_
            }) -join ', ')
}

function Get-ProbeStandInReplace {
    # The fake machine with a real stand-in in place of Edge: its start, its tree and its stop are the real ones.
    $live = New-ProbeLiveIo
    return @{
        StartEdge = {
            param($Exe, $Arguments)
            $script:Fake.Profile = ([string]$Arguments[0]) -replace '^--user-data-dir=', ''
            return Start-ProbeStandIn
        }
        Stop      = $live.Stop
    }
}

function Invoke-ProbeStopRun {
    # The body of the runspace of the Ctrl+C case: a run that waits in the middle of the measurement until it is stopped.
    param([hashtable]$Signal, [string]$Root)
    $script:TestTemp = $Root
    $script:TempRoot = $Root
    $script:Fixture = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\probe-tiles.fixture.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
    New-ProbeFake
    $io = New-ProbeFakeIo
    $replace = Get-ProbeStandInReplace
    foreach ($key in $replace.Keys) { $io[$key] = $replace[$key] }
    $script:Signal = $Signal
    $script:Fake.OnHelper = {
        param($Action)
        if ($Action -ne 'back') { return }
        $script:Signal.ids = $script:StandInIds
        $script:Signal.folder = Split-Path -Parent $script:Fake.Profile
        $script:Signal.waiting = $true
        Start-Sleep -Seconds 60
    }
    [void](Invoke-TilesProbe -Io $io -ReportDir (Join-Path $Root 'out'))
    $Signal.ended = $true
}

function Invoke-ProbeSelfTestCleanup {
    $script:StandInIds = @()
    $run = Invoke-ProbeFakeRun -Replace (Get-ProbeStandInReplace)
    $left = @(Get-ProbeAlive -Ids $script:StandInIds)
    Add-ProbeCase 'cleanup-after-the-run-ends-processes-and-folder' ($run.code -eq 0 -and $run.stepLines -ceq (Get-ProbeStepLines) -and $script:StandInIds.Count -ge 2 -and $left.Count -eq 0 -and (Get-ProbeLeftFolders).Count -eq 0) "code $($run.code), started $($script:StandInIds.Count), left $($left.Count) [$(Get-ProbeLeftText $script:StandInIds $left)], $($run.lines -join ' / ')"

    $script:StandInIds = @()
    $run = Invoke-ProbeFakeRun -Replace (Get-ProbeStandInReplace) -Change @{ OnHelper = { param($Action) if ($Action -eq 'open-tab') { throw 'planted error' } } }
    $left = @(Get-ProbeAlive -Ids $script:StandInIds)
    $report = $run.report
    Add-ProbeCase 'cleanup-after-an-exception' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'new-tab', 'new-window', 'bounds', 'close-window', 'store-app') -and $script:StandInIds.Count -ge 2 -and $left.Count -eq 0 -and (Get-ProbeLeftFolders).Count -eq 0 -and $report.error.type.Length -gt 0 -and $report.error.line -gt 0 -and $report.history.back.answered -eq $true) "code $($run.code), $($run.stepLines), left $($left.Count) [$(Get-ProbeLeftText $script:StandInIds $left)], $($run.lines -join ' / ')"

    $folder = Join-Path $script:TestTemp 'stop run'
    [void](New-Item -ItemType Directory -Path $folder -Force)
    $signal = [hashtable]::Synchronized(@{ waiting = $false; ended = $false; ids = @(); folder = '' })
    $shell = [powershell]::Create()
    try {
        [void]$shell.AddScript({
                param($Path, $Signal, $Root)
                . $Path -SelfTest
                Invoke-ProbeStopRun -Signal $Signal -Root $Root
            }).AddArgument($PSCommandPath).AddArgument($signal).AddArgument($folder)
        $async = $shell.BeginInvoke()
        for ($i = 0; $i -lt 300 -and -not $signal.waiting -and -not $async.IsCompleted; $i++) { Start-Sleep -Milliseconds 100 }
        $ranBefore = $signal.waiting -and @($signal.ids).Count -ge 2 -and (Test-Path -LiteralPath $signal.folder)
        $shell.Stop()
        $errors = @($shell.Streams.Error | ForEach-Object { $_.ToString() }) -join ' | '
        $said = @($shell.Streams.Information | ForEach-Object { [string]$_.MessageData } | Where-Object { $_ -like 'PROBLEM*' }) -join ' | '
    }
    finally { $shell.Dispose() }
    $left = @(Get-ProbeAlive -Ids ([int[]]@($signal.ids)))
    Add-ProbeCase 'cleanup-after-a-stop-writes-no-report' ($ranBefore -and -not $signal.ended -and $left.Count -eq 0 -and -not (Test-Path -LiteralPath $signal.folder) -and -not (Test-Path -LiteralPath (Join-Path $folder 'out')) -and $said -ceq '') "ran $ranBefore, ended $($signal.ended), left $($left.Count) [$(Get-ProbeLeftText ([int[]]@($signal.ids)) $left)], errors $errors, $said"

    $script:Held = $null
    $run = Invoke-ProbeFakeRun -Change @{ OnHelper = { param($Action) if ($null -eq $script:Held) { $script:Held = [System.IO.File]::Open((Join-Path $script:Fake.Profile 'lockfile'), 'Create', 'ReadWrite', 'None') } } }
    $stays = Test-Path -LiteralPath (Split-Path -Parent $script:Fake.Profile)
    $script:Held.Dispose()
    $problems = @($run.lines | Where-Object { $_ -like 'PROBLEM*' })
    $tries = $script:Fake.Now
    Add-ProbeCase 'folder-that-cannot-be-removed' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'cleanup') -and $stays -and $run.report.cleanup.folderRemoved -eq $false -and $problems.Count -ge 1 -and @($problems | Where-Object { $_.Contains($script:TestTemp) -or $_ -match 'Users' }).Count -eq 0 -and $tries -ge 10000) "code $($run.code), $($run.stepLines), stays $stays, problems [$($problems -join ' | ')]"
    Remove-Item -LiteralPath (Split-Path -Parent $script:Fake.Profile) -Recurse -Force
}

function Invoke-ProbeSelfTestTreeStop {
    # The real stop of a tree with a planted read of the list: Get-CimInstance is a function here, so the calls below this one find it first.
    $script:Plant = ''
    $script:PlantParent = 0
    $script:PlantedAt = $null
    $script:ListReads = 0
    function Get-CimInstance {
        [CmdletBinding()]
        param([Parameter(Position = 0)][string]$ClassName, [string]$Filter = '')
        $isList = $Filter -ceq ''
        if ($isList) { $script:ListReads++ }
        if ($isList -and ($script:Plant -ceq 'no-read' -or ($script:Plant -ceq 'read-fails' -and $script:ListReads -eq 1) -or ($script:Plant -ceq 'two-reads-fail' -and $script:ListReads -le 2))) { Write-Error 'planted read error'; return }
        $real = @(CimCmdlets\Get-CimInstance @PSBoundParameters)
        if ($isList -and ($script:Plant -ceq 'read-lacks-child' -or $script:Plant -ceq 'limit-of-zero') -and $script:ListReads -eq 1) { $real = @($real | Where-Object { [int]$_.ParentProcessId -ne $script:PlantParent }) }
        # A part of a list: it has other processes, but neither the reader nor the child.
        if ($isList -and $script:Plant -ceq 'part-of-list') { $real = @($real | Where-Object { [int]$_.ProcessId -ne $PID -and [int]$_.ParentProcessId -ne $script:PlantParent }) }
        if ($isList -and $script:Plant -ceq 'stays') { $real += [pscustomobject]@{ ProcessId = 2147483000; ParentProcessId = $script:PlantParent; Name = 'planted'; CreationDate = [datetime]::Now } }
        # A child that only the first read has, with a child of its own that stays.
        if ($isList -and $script:Plant -ceq 'grandchild') {
            if ($script:ListReads -eq 1) { $script:PlantedAt = [datetime]::Now; $real += [pscustomobject]@{ ProcessId = 2147483000; ParentProcessId = $script:PlantParent; Name = 'planted'; CreationDate = $script:PlantedAt } }
            $real += [pscustomobject]@{ ProcessId = 2147483001; ParentProcessId = 2147483000; Name = 'planted'; CreationDate = $script:PlantedAt }
        }
        # A pid that a child had in the first read, and that a process of another parent has later.
        if ($isList -and $script:Plant -ceq 'pid-used-again') {
            $owner = 0
            if ($script:ListReads -eq 1) { $owner = $script:PlantParent }
            $real += [pscustomobject]@{ ProcessId = 2147483000; ParentProcessId = $owner; Name = 'planted'; CreationDate = [datetime]::Now }
        }
        # A process of an old parent that had the pid of this one: it is alive and older than the new parent.
        if (-not $isList -and $script:Plant -ceq 'older-child') { $real = @([pscustomobject]@{ ProcessId = $PID; CreationDate = (Get-Process -Id $PID).StartTime.AddMinutes(-1) }) + $real }
        return $real
    }
    function Stop-Process {
        [CmdletBinding()]
        param([int]$Id, [switch]$Force)
        if ($script:Plant -ceq 'root-stays' -and $Id -eq $script:PlantParent) { return }
        Microsoft.PowerShell.Management\Stop-Process @PSBoundParameters
    }

    $script:Plant = 'older-child'
    $script:StandInIds = @()
    $parent = Start-ProbeStandIn
    $script:Plant = ''
    Stop-ProbeTree -Process $parent
    $left = @(Get-ProbeAlive -Ids $script:StandInIds)
    Add-ProbeCase 'stand-in-takes-no-process-older-than-its-parent' ($script:StandInIds.Count -eq 2 -and $script:StandInIds -notcontains $PID -and $left.Count -eq 0) "started $($script:StandInIds.Count), left $($left.Count) [$(Get-ProbeLeftText $script:StandInIds $left)]"

    # The run with a stop that proves nothing: the facts of the cleanup are good, so only the flag of the stop can fail the step.
    $limit = $script:TreeLimitMs
    $rootEnd = $script:RootEndMs
    try {
        $script:TreeLimitMs = 1000
        $script:Plant = 'no-read'
        $script:StandInIds = @()
        $run = Invoke-ProbeFakeRun -Replace (Get-ProbeStandInReplace)
    }
    finally { $script:TreeLimitMs = $limit; $script:Plant = '' }
    $left = @(Get-ProbeAlive -Ids $script:StandInIds)
    Add-ProbeCase 'cleanup-fails-when-a-child-can-still-run' ($run.code -eq 1 -and $run.stepLines -ceq (Get-ProbeStepLines -Fail 'cleanup') -and $run.report.cleanup.edgeLeft -eq 0 -and @($run.lines | Where-Object { $_ -like 'PROBLEM process*' }).Count -eq 1) "code $($run.code), $($run.lines -join ' / ')"
    foreach ($id in $left) { Get-Process -Id $id -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -eq 'wscript' } | Microsoft.PowerShell.Management\Stop-Process -Force -ErrorAction SilentlyContinue }

    $cases = [ordered]@{
        'read-fails'       = 'stop-with-a-failed-read-ends-the-child'
        'read-lacks-child' = 'stop-with-a-read-that-lacks-the-child-ends-it'
        'no-read'          = 'stop-with-no-read-says-that-a-child-can-still-run'
        'stays'            = 'stop-names-a-process-that-stays-in-the-list'
        'part-of-list'     = 'stop-does-not-trust-a-part-of-the-list'
        'grandchild'       = 'stop-finds-a-grandchild-whose-parent-is-gone'
        'pid-used-again'   = 'stop-leaves-a-process-that-got-the-pid-of-a-child'
        'limit-of-zero'    = 'stop-reads-again-after-a-stop-also-past-the-limit'
        'two-reads-fail'   = 'stop-ends-a-child-that-only-the-last-read-shows'
        'root-stays'       = 'stop-says-that-the-process-did-not-end'
    }
    try {
        $script:RootEndMs = 500
        foreach ($plant in $cases.Keys) {
            $script:TreeLimitMs = 1000
            if ($plant -ceq 'limit-of-zero' -or $plant -ceq 'two-reads-fail') { $script:TreeLimitMs = 0 }
            $script:Plant = ''
            $script:StandInIds = @()
            $parent = Start-ProbeStandIn
            $script:PlantParent = $parent.Id
            $script:ListReads = 0
            $script:Plant = $plant
            $said = @(& { Stop-ProbeTree -Process $parent } 6>&1 | ForEach-Object { [string]$_ })
            $script:Plant = ''
            $left = @(Get-ProbeAlive -Ids $script:StandInIds)
            $detail = "started $($script:StandInIds.Count), left $($left.Count) [$(Get-ProbeLeftText $script:StandInIds $left)], reads $($script:ListReads), said $($said -join ' / ')"
            # The plant took effect only when the list was read again.
            $started = $script:StandInIds.Count -eq 2 -and $script:ListReads -ge 2
            $line = "PROBLEM process $($parent.Id) or a child of it can still run"
            if ($plant -ceq 'no-read' -or $plant -ceq 'part-of-list') {
                # The child cannot be found, so it lives, and the line says so. The parent is stopped.
                $ok = $started -and $left.Count -eq 1 -and (Get-ProbeLeftText $script:StandInIds $left) -ceq "child wscript $($script:StandInIds[1])" -and ($said -join '|') -ceq "$line (the list of processes cannot be read whole)."
            }
            elseif ($plant -ceq 'stays') { $ok = $started -and $left.Count -eq 0 -and ($said -join '|') -ceq "$line (still in the list: 2147483000)." }
            elseif ($plant -ceq 'grandchild') { $ok = $started -and $left.Count -eq 0 -and ($said -join '|') -ceq "$line (still in the list: 2147483001)." }
            elseif ($plant -ceq 'two-reads-fail') { $ok = $started -and $script:ListReads -eq 3 -and $left.Count -eq 0 -and ($said -join '|') -ceq "$line (still in the list: $($script:StandInIds[1]))." }
            elseif ($plant -ceq 'root-stays') { $ok = $started -and (Get-ProbeLeftText $script:StandInIds $left) -ceq "parent wscript $($parent.Id)" -and ($said -join '|') -ceq "$line (it did not end)." }
            else { $ok = $started -and $left.Count -eq 0 -and $said.Count -eq 0 }
            Add-ProbeCase $cases[$plant] $ok $detail
            foreach ($id in $left) { Get-Process -Id $id -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -eq 'wscript' } | Microsoft.PowerShell.Management\Stop-Process -Force -ErrorAction SilentlyContinue }
        }
    }
    finally { $script:TreeLimitMs = $limit; $script:RootEndMs = $rootEnd; $script:Plant = '' }
}

function Invoke-ProbeSelfTestLive {
    # The real functions on this process, a temporary folder and programs of Windows with no window. No Edge and no Store app starts.
    $io = New-ProbeLiveIo
    $identity = & $io.Identity
    $machine = & $io.Machine
    Add-ProbeCase 'live-identity-and-machine' ($identity.computer -ceq $env:COMPUTERNAME -and $identity.user -ceq $env:USERNAME -and $machine.windows -match '^\d+\.\d+\.\d+$' -and $machine.elevated -is [bool] -and @(& $io.Running | Where-Object { $_ -ne 'MediaStation' }).Count -eq 0) "computer $($identity.computer), windows $($machine.windows)"

    $saved = $env:LOCALAPPDATA
    try {
        Set-CheckContext -LockPath (Join-Path $script:TestTemp 'foreground.lock')
        $lock = & $io.LockWait
        Add-ProbeCase 'live-lock-is-free' ($lock -ceq '') "lock '$lock'"
    }
    finally { Set-CheckContext -LockPath (Join-Path $saved 'MediaStation\pause-measure\foreground.lock') }

    $node = & $io.NodePath
    $version = ''
    if ($node) { $version = [string](& $io.NodeVersion $node) }
    $cmd = Join-Path $env:SystemRoot 'System32\cmd.exe'
    $edge = [string](& $io.EdgePath)
    Add-ProbeCase 'live-node-and-versions' ($version -match '^v\d+\.\d+\.\d+$' -and (& $io.FileVersion $cmd) -match '^\d+\.' -and ($edge -eq '' -or $edge.EndsWith('msedge.exe'))) "node $version, edge $edge"

    Initialize-ProbeNativeType
    $windows = @(& $io.Windows)
    $bad = @($windows | Where-Object { $null -eq $_.className -or @($_.rect).Count -ne 4 -or @($_.monitor).Count -ne 4 })
    $owned = @($windows | Where-Object { $_.pid -gt 0 -and $_.hwnd -ne 0 })
    Add-ProbeCase 'live-windows-are-read' ($bad.Count -eq 0 -and $windows.Count -gt 1 -and $owned.Count -eq $windows.Count) "windows $($windows.Count), with a process $($owned.Count), bad $($bad.Count)"

    # The AppUserModel.ID is read from a real window that is never shown.
    Initialize-ProbeSelfTestWindow
    $handle = [TilesProbe.HiddenWindow]::Create()
    try {
        $none = [TilesProbe.Native]::Aumid($handle)
        $set = [TilesProbe.HiddenWindow]::SetAumid($handle, 'Probe.SelfTest_0000000000000!App')
        $read = [TilesProbe.Native]::Aumid($handle)
    }
    finally { [void][TilesProbe.HiddenWindow]::DestroyWindow($handle) }
    Add-ProbeCase 'live-app-user-model-id-of-a-window' ($none -ceq '' -and $set -eq 0 -and $read -ceq 'Probe.SelfTest_0000000000000!App') "before '$none', set $set, read '$read'"

    $processes = @(& $io.Processes)
    $self = Get-Process -Id $PID
    $tree = @(Get-ProbeTreeIdsFrom -Processes $processes -RootId $PID -RootStart $self.StartTime)
    $none = @(Get-ProbeProfileIds -Run @{ Profile = (Join-Path $script:TestTemp 'no profile') } -Processes $processes)
    Add-ProbeCase 'live-processes-and-start-time' ($tree -contains $PID -and $none.Count -eq 0 -and (& $io.Started $PID) -eq $self.StartTime -and $null -eq (& $io.Started 2147483000)) "tree $($tree.Count), profile $($none.Count)"

    $activation = @(& $io.Activate 'NoSuch.ProbeApp_0000000000000!App')
    Add-ProbeCase 'live-activation-of-an-unknown-app-fails' ($activation.Count -eq 2 -and $activation[0] -ne 0 -and $activation[1] -eq 0) "result $($activation -join ', ')"

    # The arguments of Edge reach a child whole, also with a space in the folder, and the child has no __COMPAT_LAYER.
    $record = Join-Path $script:TestTemp 'arguments.txt'
    $script = Join-Path $script:TestTemp 'arguments.js'
    [System.IO.File]::WriteAllText($script, "var all = []; for (var i = 0; i < WScript.Arguments.length; i++) { all.push(WScript.Arguments.Item(i)); } all.push('layer=' + new ActiveXObject('WScript.Shell').Environment('Process').Item('__COMPAT_LAYER')); var file = new ActiveXObject('Scripting.FileSystemObject').CreateTextFile('$($record.Replace('\', '\\'))', true, true); file.Write(all.join('\n')); file.Close();")
    $edgeArguments = @(Get-CheckBrowserArguments -ProfileDir (Join-Path $script:TestTemp 'a profile') -Port 0)
    $layer = $env:__COMPAT_LAYER
    try {
        $env:__COMPAT_LAYER = 'RunAsInvoker'
        $process = & $io.StartEdge (Join-Path $env:SystemRoot 'System32\wscript.exe') (@('//B', '//Nologo', $script) + $edgeArguments)
        $ended = $process.WaitForExit(30000)
    }
    finally { $env:__COMPAT_LAYER = $layer }
    $seen = @()
    if (Test-Path -LiteralPath $record) { $seen = @([System.IO.File]::ReadAllText($record) -split "`n") }
    Add-ProbeCase 'live-start-keeps-the-arguments-and-drops-compat-layer' ($ended -and ($seen -join '|') -ceq (($edgeArguments + 'layer=') -join '|')) ($seen -join ' | ')

    $port = Join-Path $script:TestTemp 'DevToolsActivePort'
    [System.IO.File]::WriteAllText($port, "51234`n/devtools/browser/x")
    $lines = @(& $io.PortFile $port)
    Add-ProbeCase 'live-port-file' ($lines.Count -eq 2 -and $lines[0] -ceq '51234' -and @(& $io.PortFile (Join-Path $script:TestTemp 'no-file')).Count -eq 0) ($lines -join ' | ')

    $script:StandInIds = @()
    $standIn = Start-ProbeStandIn
    & $io.StopId $standIn.Id
    $left = @(Get-ProbeAlive -Ids $script:StandInIds)
    Add-ProbeCase 'live-stop-ends-the-child-too' ($script:StandInIds.Count -ge 2 -and $left.Count -eq 0) "started $($script:StandInIds.Count), left $($left.Count) [$(Get-ProbeLeftText $script:StandInIds $left)]"

    $folder = Join-Path $script:TestTemp 'to remove'
    [void](New-Item -ItemType Directory -Path (Join-Path $folder 'inside') -Force)
    & $io.RemoveFolder $folder
    Add-ProbeCase 'live-remove-folder' (-not (Test-Path -LiteralPath $folder)) 'the folder stays'
    $guid = [Guid]::NewGuid().ToString('N')
    $own = Join-Path $script:TempRoot "probe-tiles-$guid"
    $foreign = @($script:TempRoot, (Join-Path $script:TempRoot 'other'), (Join-Path $own 'profile'), (Join-Path $env:SystemRoot "probe-tiles-$guid"), (Join-Path $script:TempRoot 'probe-tiles-1'), '')
    Add-ProbeCase 'only-the-folder-of-the-probe-is-removed' ((Test-ProbeOwnFolder $own) -and @($foreign | Where-Object { Test-ProbeOwnFolder $_ }).Count -eq 0) (($foreign | Where-Object { Test-ProbeOwnFolder $_ }) -join ', ')

    # The real helper: refused with no variable of the live run, and no connection on a free port under it. No Edge listens there.
    $work = Join-Path $script:TestTemp 'helper'
    [void](New-Item -ItemType Directory -Path $work -Force)
    $owner = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    $manual = $script:HelperManual
    $limit = $script:HelperLimitMs
    try {
        $script:HelperManual = $false
        Set-ForegroundLockEnvOwner $null
        $refused = & $io.Helper $node (Get-FreePort) 'targets' '' $work
        Set-ForegroundLockEnvOwner $PID
        $alone = & $io.Helper $node (Get-FreePort) 'close' 'new-tab' $work
        # With -Manual the helper gets --manual, so it runs with no variable of the live run.
        $script:HelperManual = $true
        Set-ForegroundLockEnvOwner $null
        $manualRun = & $io.Helper $node (Get-FreePort) 'targets' '' $work
        # A server that takes the connection and never answers: the probe stops the helper at its own limit.
        $script:HelperLimitMs = 1
        $silent = New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback), 0
        $silent.Start()
        try { $hung = & $io.Helper $node $silent.LocalEndpoint.Port 'targets' '' $work } finally { $silent.Stop() }
        Add-ProbeCase 'live-helper-that-hangs-is-stopped' ($null -eq $hung.exit -and $hung.text -ceq '' -and $script:HelperProcess.HasExited) "exit '$($hung.exit)', text '$($hung.text)'"
    }
    finally { $script:HelperLimitMs = $limit; $script:HelperManual = $manual; Set-ForegroundLockEnvOwner $owner }
    Add-ProbeCase 'live-helper-refusal-and-no-connection' ($refused.exit -eq 2 -and $refused.text -match 'not-under-runner' -and $alone.exit -eq 1 -and $alone.text -match 'no connection' -and $manualRun.exit -eq 1 -and $manualRun.text -match 'no connection') "refused $($refused.exit) $($refused.text); alone $($alone.exit) $($alone.text); manual $($manualRun.exit) $($manualRun.text)"
}

function Initialize-ProbeSelfTestWindow {
    # A window that is never shown, with an AppUserModel.ID.
    if ('TilesProbe.HiddenWindow' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace TilesProbe {
    public static class HiddenWindow {
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Key { public Guid format; public uint id; }
        [StructLayout(LayoutKind.Sequential)] struct Value { public ushort type; public ushort r1, r2, r3; public IntPtr pointer; public IntPtr extra; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IStore {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out Key key);
            [PreserveSig] int GetValue(ref Key key, out Value value);
            [PreserveSig] int SetValue(ref Key key, ref Value value);
            [PreserveSig] int Commit();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint exStyle, string className, string name, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr hWnd);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hWnd, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IStore store);

        // Style 0: without WS_VISIBLE the window never shows.
        public static IntPtr Create() { return CreateWindowExW(0, "STATIC", null, 0, 0, 0, 10, 10, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); }

        public static int SetAumid(IntPtr hWnd, string text) {
            Guid iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
            IStore store;
            int result = SHGetPropertyStoreForWindow(hWnd, ref iid, out store);
            if (result != 0) return result;
            Value value = new Value();
            value.type = 31;
            value.pointer = Marshal.StringToCoTaskMemUni(text);
            try {
                Key key = new Key();
                key.format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
                key.id = 5;
                return store.SetValue(ref key, ref value);
            } finally { Marshal.FreeCoTaskMem(value.pointer); Marshal.ReleaseComObject(store); }
        }
    }
}
'@
}

function Invoke-ProbeSelfTestRules {
    # AD-21: the probe as a child with no variable of the live run and no -Manual. It sees no Edge, so a broken gate starts nothing.
    $powershell = (Get-Process -Id $PID).Path
    $folder = Join-Path $script:TestTemp 'gate'
    $outPath = Join-Path $script:TestTemp 'gate.out'
    $names = @('ProgramFiles', 'ProgramFiles(x86)', 'LOCALAPPDATA')
    $saved = @{}
    foreach ($name in $names) { $saved[$name] = [Environment]::GetEnvironmentVariable($name) }
    $owner = [Environment]::GetEnvironmentVariable('MS_FOREGROUND_LOCK_OWNER')
    try {
        Set-ForegroundLockEnvOwner $null
        foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, (Join-Path $script:TestTemp 'no programs')) }
        $arguments = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath, '-OutDir', $folder, '-LockWaitMinutes', '1')
        $process = Start-ProbeProcess -FilePath $powershell -Arguments $arguments -OutPath $outPath -ErrPath (Join-Path $script:TestTemp 'gate.err')
        if (-not $process.WaitForExit(90000)) { Stop-ProbeTree -Process $process }
    }
    finally {
        foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
        if ($null -ne $owner) { Set-ForegroundLockEnvOwner $owner }
    }
    $lines = @(Get-Content -LiteralPath $outPath)
    $stepLines = @($lines | Where-Object { $_ -like 'STEP *' }) -join '; '
    Add-ProbeCase 'not-under-runner-without-manual' ($process.ExitCode -eq 2 -and $stepLines -ceq (Get-ProbeStepLines 'COULD-NOT-RUN not-under-runner') -and @($lines | Where-Object { $_ -like 'VERDICT could not run: not-under-runner*' }).Count -eq 1 -and -not (Test-Path -LiteralPath $folder)) "code $($process.ExitCode), $($lines -join ' / ')"

    $ast = [System.Management.Automation.Language.Parser]::ParseFile($PSCommandPath, [ref]$null, [ref]$null)
    $uses = @(Get-ProbeForbiddenUses -Ast $ast)
    $helper = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'probe-tiles.mjs'))
    $inHelper = @([regex]::Matches($helper, ('(?i)\.title\b|openService' + 'Profile|profiles[\\/]')) | ForEach-Object { $_.Value })
    Add-ProbeCase 'source-reads-no-title-and-no-service-profile' ($uses.Count -eq 0 -and $inHelper.Count -eq 0) (($uses + $inHelper) -join ' | ')
    $samples = @(
        ('$process.MainWindow' + 'Title'),
        '$target.title',
        ('Add-Type -MemberDefinition ''static extern int GetWindow' + 'TextW(IntPtr h);'''),
        ('openService' + 'Profile'),
        ('Join-Path $env:LOCALAPPDATA ''MediaStation\pro' + 'files\netflix'''),
        ('"$root/pro' + 'files/netflix"')
    )
    $unseen = @($samples | Where-Object { @(Get-ProbeForbiddenUses -Ast ([System.Management.Automation.Language.Parser]::ParseInput($_, [ref]$null, [ref]$null))).Count -eq 0 })
    $clean = @(Get-ProbeForbiddenUses -Ast ([System.Management.Automation.Language.Parser]::ParseInput('$window.className; $target.targetId; ''--user-data-dir=profile''', [ref]$null, [ref]$null)))
    Add-ProbeCase 'ast-rule-finds-the-forbidden-samples' ($unseen.Count -eq 0 -and $clean.Count -eq 0) "not found: $($unseen -join ' | '); wrongly found: $($clean -join ' | ')"
    $cases = @(@('--no-first-run', '--no-first-run'), @('a b\', '"a b\\"'), @('x "y"', '"x \"y\""'), @('', '""'))
    $wrong = @($cases | Where-Object { (ConvertTo-ProbeArgument $_[0]) -cne $_[1] } | ForEach-Object { ConvertTo-ProbeArgument $_[0] })
    Add-ProbeCase 'arguments-are-quoted' ($wrong.Count -eq 0) ($wrong -join ' | ')
}

function Invoke-ProbeSelfTest {
    $script:caseLedger = New-Object 'System.Collections.Generic.HashSet[string]'
    $script:caseCount = 0
    $script:caseFailed = 0
    # A space in the folder: the profile of Edge is under it.
    $script:TestTemp = Join-Path ([System.IO.Path]::GetTempPath()) ('probe tiles selftest ' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $script:TestTemp -Force)
    $tempRoot = $script:TempRoot
    $script:TempRoot = $script:TestTemp
    try {
        $script:Fixture = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot 'fixtures\probe-tiles.fixture.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
        Invoke-ProbeSelfTestRuns
        Invoke-ProbeSelfTestFacts
        Invoke-ProbeSelfTestCleanup
        Invoke-ProbeSelfTestTreeStop
        Invoke-ProbeSelfTestLive
        Invoke-ProbeSelfTestRules
    }
    catch {
        $crash = $_.Exception.Message + ' (line ' + $_.InvocationInfo.ScriptLineNumber + ')'
        # The crash can come from Write-CaseResult itself (a case name used twice): then the FAIL is printed here, not through it.
        try { Add-ProbeCase -Name 'selftest-did-not-crash' -Ok $false -Detail $crash }
        catch { $script:caseFailed++; Write-Host ('CASE FAIL selftest-did-not-crash: ' + $crash) }
    }
    finally {
        $script:TempRoot = $tempRoot
        Remove-Item -LiteralPath $script:TestTemp -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($script:caseFailed -gt 0) { Write-Host ('SELFTEST FAIL ({0} of {1} cases)' -f $script:caseFailed, $script:caseCount); return 1 }
    Write-Host ('SELFTEST PASS ({0} cases)' -f $script:caseCount)
    return 0
}

# --- Main. ---

# The Ctrl+C case of the self-test dot-sources the script into a runspace: it takes the functions only.
if ($MyInvocation.InvocationName -eq '.') { return }
if ($SelfTest) { exit (Invoke-ProbeSelfTest) }
$io = New-ProbeLiveIo
Initialize-ProbeNativeType
if (-not $OutDir) { $OutDir = Join-Path $env:LOCALAPPDATA ('MediaStation\logs\tiles-probe-' + (Get-Date).ToString('yyyyMMdd-HHmmss')) }
$OutDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
exit @(Invoke-TilesProbe -Io $io -ReportDir $OutDir)[-1]
