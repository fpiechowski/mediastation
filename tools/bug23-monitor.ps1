<#
.SYNOPSIS
    Bug 23 (ticket 33): background monitoring of the display for the "screen goes dark with noise after a Netflix start
    or a wake" trials, and the per-trial evidence with fragments of +-10 s around the user's markers.

.DESCRIPTION
    Everything is written to %LOCALAPPDATA%\MediaStation\bug23 (outside any worktree):
      samples-<yyyyMMdd>.jsonl  one display sample per second (UTC date): QueryDisplayConfig paths (source and active
                                size, refresh, output technology, target available) with DisplayConfigGetDeviceInfo
                                (monitor name, advanced colour: HDR supported/enabled, bits per colour, encoding) and
                                WmiMonitorBasicDisplayParams (instance, active)
      markers.jsonl             one line per marker key press (GetAsyncKeyState, no focus change):
                                Scroll Lock = "zanik" (picture gone now), Pause = "powrot" (picture back)
      trials.jsonl              start, step and stop records of each trial (kind, variant, start type, boot type, Edge
                                startup boost, Edge command line, window activation, CDP calls, files)
      agent-status.json         heartbeat of the agent; agent.log its own log
      cmd\                      command files from the unelevated side to the elevated agent (WPR start, save, cancel, stop)
      wpr\trial-<n>.etl         WPR trace (profile GPU, file mode) of trial n
      trial-<n>-*.{jsonl,json,log,txt}  MediaStation log slice, Windows events, Edge log, Edge GPU info, CDP events (d),
                                summary
      report-<n>.txt            -Report output

    Variants (the breakdown of MediaStation, ticket 33):
      a  full MediaStation: the user starts Netflix from its tile (cold after a restart, warm, or a wake from sleep).
      b  msedge alone on profiles\netflix with the flags of BrowserLaunch.BuildArguments (port 9224, --kiosk) and the
         driver's startUrl in place of InitialUrl (about:blank), plus --log-file in bug23 and -ExtraEdgeArgs; no CDP and no
         window change during the trial. The startUrl replaces about:blank because without CDP nothing would leave the blank
         page and a kiosk window has no address bar (decision of 2026-11-07, plan Change Log).
      c  b with MediaStation running and its shell in the foreground, then the activation of
         WindowCommandExecutor.Activate: restore when minimized, foreground (direct, Alt, AttachThreadInput), raise of the
         Chromium kiosk window over the taskbar; no CDP. MediaStation does not adopt this Edge (its probe runs at its start).
      d  b, then CDP with the host methods of AD-1 on the first page target: Runtime.addBinding, Page.enable,
         Page.addScriptToEvaluateOnNewDocument with runtime.js wrapped as BrowserLaunch.BuildInitScript,
         Browser.getVersion, Page.reload; the session stays open for the trial and adds the binding again after each
         main frame navigation, as the host does; no window change. Its events go to trial-<n>-cdp.jsonl.
      After a trial of b, c or d: SystemInfo.getInfo over CDP to trial-<n>-gpu.json, then the browser is closed.

    Modes (one per call):
      -Install    One UAC prompt. Copies this script and MediaStation.Checks.psm1 to %ProgramData%\MediaStation-Bug23\bin
                  (Administrators and SYSTEM may write there, Users only read; -Uninstall removes it), registers the tasks
                  MediaStation-Bug23Agent (at logon, highest privileges: samples, markers, WPR) and
                  MediaStation-Bug23Cold (at logon, normal privileges: runs an armed cold trial), starts the agent and
                  waits for its `ready` (60 s).
      -Agent      The elevated background loop (run by the task; not by hand).
      -Trial -Kind a-warm|a-wake|b|c|d -Number n [-Seconds 90] [-ExtraEdgeArgs "..."]
                  One trial in the calling shell; nothing on the screen is touched except the Edge of b, c and d (and
                  the activation of c). a-warm: MediaStation runs, Netflix does not (the user starts the tile). a-wake:
                  MediaStation runs; the user puts UM760 to sleep and wakes it. b, d: MediaStation closed. c: MediaStation
                  runs with its shell in the foreground, Netflix does not. -ExtraEdgeArgs only for b, c, d (split on white
                  space, e.g. "--enable-logging --v=1"; the Edge log file fills only with --enable-logging).
      -ArmCold -Kind a|b|c|d -Number n [-Seconds 90] [-ExtraEdgeArgs "..."]
                  Arms a cold trial: after the next restart and logon the Cold task waits for the agent's `ready`
                  (60 s), records the trial start and only then starts MediaStation (a, c) or Edge alone (b, d); for c
                  it waits up to 60 s for the shell in the foreground first. Use Restart, not Shut down.
      -Report -Number n   Fragments of +-10 s around each marker of the trial from all sources.
      -Uninstall  One UAC prompt. Stops the agent, cancels WPR, removes the MediaStation-Bug23* tasks; data stays.
      -SelfTest   Offline tests of the evidence logic; exit 0 when all pass.

    Exit codes: 0 done, 1 failure (for -Report: no files of that trial), 2 the trial could not start, or for -Install
    the agent is not ready (reason printed).
    Windows PowerShell 5.1; ASCII only, because Windows PowerShell reads a file without BOM as ANSI.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/bug23-monitor.ps1 -Trial -Kind a-warm -Number 1
.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/bug23-monitor.ps1 -ArmCold -Kind b -Number 21 -ExtraEdgeArgs "--enable-logging --v=1"
#>
param(
    [switch]$Install,
    [switch]$Agent,
    [switch]$Trial,
    [switch]$ArmCold,
    [switch]$ColdRun,
    [switch]$Report,
    [switch]$Uninstall,
    [switch]$SelfTest,
    [ValidateSet('', 'a', 'a-cold', 'a-warm', 'a-wake', 'b', 'c', 'd')][string]$Kind = '',
    [ValidateRange(0, 9999)][int]$Number = 0,
    [ValidateRange(10, 7200)][int]$Seconds = 90,
    [string[]]$ExtraEdgeArgs = @(),
    [string]$MediaStation = '',
    [string]$Root = (Join-Path $env:LOCALAPPDATA 'MediaStation\bug23'),
    [string]$LogsDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\logs'),
    [string]$ProfileDir = (Join-Path $env:LOCALAPPDATA 'MediaStation\profiles\netflix'),
    [int]$CdpPort = 9224,
    # Only for a smoke run of the tool (with -ProfileDir, -CdpPort, -Root of its own): replaces the driver's startUrl.
    [string]$StartUrl = '',
    [ValidateRange(0, 240)][int]$LockWaitMinutes = 5,
    [string]$ResultFile = ''
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Force -DisableNameChecking
Set-ChecksPSModulePath

$script:Utf8 = New-Object System.Text.UTF8Encoding $false
$script:Inv = [System.Globalization.CultureInfo]::InvariantCulture
$script:AgentTask = 'MediaStation-Bug23Agent'
$script:ColdTask = 'MediaStation-Bug23Cold'
# The copy the tasks run (the agent task elevated): created by the elevated -Install, writable only by Administrators and
# SYSTEM, removed by the elevated -Uninstall.
$script:InstallDir = Join-Path $env:ProgramData 'MediaStation-Bug23'
$script:BinDir = Join-Path $script:InstallDir 'bin'
$script:WindowSeconds = 10
$script:HeartbeatMaxSeconds = 5
$script:ReadySeconds = 60
$script:InitialUrl = 'about:blank'
$script:DefaultStartUrl = 'https://www.netflix.com/browse'
# BrowserLaunch.PageConfigParameter, PageProtocol.BindingName and DeliverEventName (-SelfTest compares them with the source).
$script:PageConfigParameter = '__msPageConfig'
$script:BindingName = '__msBridge'
$script:DeliverEventName = '__msDeliver'
$script:EdgeWindowSeconds = 20
$script:CdpSeconds = 20
$script:ShellSeconds = 60
$script:InjectionMarker = 0x4D530001
# Windows logs read for a trial; a log that does not exist or is not readable without elevation is skipped.
$script:EventLogs = @('System', 'Application', 'Microsoft-Windows-DxgKrnl-Admin', 'Microsoft-Windows-DxgKrnl-Operational',
    'Microsoft-Windows-Kernel-PnP/Configuration', 'Microsoft-Windows-Kernel-Power/Thermal-Operational')
# MediaStation log lines named in the trial summary (windowCommand only with type ActivateWindow).
$script:KeyMessages = @('start', 'stop', 'appLaunch', 'appWindowAttached', 'pageScreen', 'systemResumed', 'powerSignal')
$script:OutputTechnology = @{ '4294967295' = 'other'; '0' = 'hd15'; '4' = 'dvi'; '5' = 'hdmi'; '6' = 'lvds'; '10' = 'dp'; '11' = 'dpEmbedded';
    '12' = 'udi'; '13' = 'udiEmbedded'; '15' = 'miracast'; '16' = 'indirectWired'; '17' = 'indirectVirtual'; '18' = 'dpTunneled';
    '2147483648' = 'internal' }

# Injected by -SelfTest: the Windows event source of the report.
$script:EventReader = $null

# ---------------------------------------------------------------------------------------------------------------------
# Native helpers: display sampling and the marker keys.
# ---------------------------------------------------------------------------------------------------------------------

function Initialize-Native {
    if ('Bug23.Display' -as [type]) { return }
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Bug23 {
    public class PathSample {
        public uint SourceId; public uint TargetId; public string Adapter; public string Name; public int NameRc;
        public uint Tech; public double Refresh; public uint SrcW; public uint SrcH; public uint ActW; public uint ActH;
        public double VSync; public bool Available; public int ColorRc; public bool HdrSupported; public bool HdrEnabled;
        public uint Bpc; public uint Encoding;
    }

    public static class Display {
        const uint QDC_ONLY_ACTIVE_PATHS = 2;
        const uint INVALID_IDX = 0xFFFFFFFF;

        [StructLayout(LayoutKind.Sequential)] public struct LUID { public uint LowPart; public int HighPart; }
        [StructLayout(LayoutKind.Sequential)] public struct RATIONAL { public uint Numerator; public uint Denominator; }
        [StructLayout(LayoutKind.Sequential)] public struct SOURCE_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint statusFlags; }
        [StructLayout(LayoutKind.Sequential)] public struct TARGET_INFO {
            public LUID adapterId; public uint id; public uint modeInfoIdx; public uint outputTechnology; public uint rotation;
            public uint scaling; public RATIONAL refreshRate; public uint scanLineOrdering; public int targetAvailable; public uint statusFlags;
        }
        [StructLayout(LayoutKind.Sequential)] public struct PATH_INFO { public SOURCE_INFO sourceInfo; public TARGET_INFO targetInfo; public uint flags; }
        [StructLayout(LayoutKind.Explicit, Size = 64)] public struct MODE_INFO {
            [FieldOffset(0)] public uint infoType; [FieldOffset(4)] public uint id; [FieldOffset(8)] public LUID adapterId;
            [FieldOffset(16)] public ulong pixelRate; [FieldOffset(24)] public RATIONAL hSyncFreq; [FieldOffset(32)] public RATIONAL vSyncFreq;
            [FieldOffset(40)] public uint activeCx; [FieldOffset(44)] public uint activeCy; [FieldOffset(48)] public uint totalCx;
            [FieldOffset(52)] public uint totalCy; [FieldOffset(56)] public uint videoStandard; [FieldOffset(60)] public uint vScanLineOrdering;
            [FieldOffset(16)] public uint srcWidth; [FieldOffset(20)] public uint srcHeight;
        }
        [StructLayout(LayoutKind.Sequential)] public struct HEADER { public uint type; public uint size; public LUID adapterId; public uint id; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct TARGET_NAME {
            public HEADER header; public uint flags; public uint outputTechnology; public ushort edidManufactureId; public ushort edidProductCodeId;
            public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string monitorDevicePath;
        }
        [StructLayout(LayoutKind.Sequential)] public struct COLOR_INFO { public HEADER header; public uint value; public uint colorEncoding; public uint bitsPerColorChannel; }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPath, out uint numMode);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint numPath, [Out] PATH_INFO[] paths, ref uint numMode, [Out] MODE_INFO[] modes, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref TARGET_NAME request);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref COLOR_INFO request);

        public static int Query(out PathSample[] result) {
            result = new PathSample[0];
            uint np = 0, nm = 0;
            PATH_INFO[] paths = null; MODE_INFO[] modes = null;
            int rc = 0;
            for (int attempt = 0; attempt < 3; attempt++) {
                rc = GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out np, out nm);
                if (rc != 0) return rc;
                paths = new PATH_INFO[np]; modes = new MODE_INFO[nm];
                rc = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero);
                if (rc != 122) break;
            }
            if (rc != 0) return rc;
            List<PathSample> list = new List<PathSample>();
            for (int i = 0; i < np; i++) {
                PATH_INFO p = paths[i];
                PathSample s = new PathSample();
                s.SourceId = p.sourceInfo.id; s.TargetId = p.targetInfo.id;
                s.Adapter = p.targetInfo.adapterId.HighPart.ToString("X") + ":" + p.targetInfo.adapterId.LowPart.ToString("X");
                s.Tech = p.targetInfo.outputTechnology;
                s.Refresh = p.targetInfo.refreshRate.Denominator == 0 ? 0 : (double)p.targetInfo.refreshRate.Numerator / p.targetInfo.refreshRate.Denominator;
                s.Available = p.targetInfo.targetAvailable != 0;
                if (p.sourceInfo.modeInfoIdx != INVALID_IDX && p.sourceInfo.modeInfoIdx < nm && modes[p.sourceInfo.modeInfoIdx].infoType == 1) {
                    s.SrcW = modes[p.sourceInfo.modeInfoIdx].srcWidth; s.SrcH = modes[p.sourceInfo.modeInfoIdx].srcHeight;
                }
                if (p.targetInfo.modeInfoIdx != INVALID_IDX && p.targetInfo.modeInfoIdx < nm && modes[p.targetInfo.modeInfoIdx].infoType == 2) {
                    MODE_INFO m = modes[p.targetInfo.modeInfoIdx];
                    s.ActW = m.activeCx; s.ActH = m.activeCy;
                    s.VSync = m.vSyncFreq.Denominator == 0 ? 0 : (double)m.vSyncFreq.Numerator / m.vSyncFreq.Denominator;
                }
                TARGET_NAME name = new TARGET_NAME();
                name.header.type = 2; name.header.size = (uint)Marshal.SizeOf(typeof(TARGET_NAME));
                name.header.adapterId = p.targetInfo.adapterId; name.header.id = p.targetInfo.id;
                s.NameRc = DisplayConfigGetDeviceInfo(ref name);
                s.Name = s.NameRc == 0 ? name.monitorFriendlyDeviceName : "";
                COLOR_INFO color = new COLOR_INFO();
                color.header.type = 9; color.header.size = (uint)Marshal.SizeOf(typeof(COLOR_INFO));
                color.header.adapterId = p.targetInfo.adapterId; color.header.id = p.targetInfo.id;
                s.ColorRc = DisplayConfigGetDeviceInfo(ref color);
                if (s.ColorRc == 0) {
                    s.HdrSupported = (color.value & 1) != 0; s.HdrEnabled = (color.value & 2) != 0;
                    s.Bpc = color.bitsPerColorChannel; s.Encoding = color.colorEncoding;
                }
                list.Add(s);
            }
            result = list.ToArray();
            return 0;
        }
    }

    // Polls Scroll Lock and Pause every 20 ms on its own thread and appends one JSON line per press; never touches focus.
    public static class KeyWatch {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        static Thread thread; static volatile bool stopping; static string path;
        public static ConcurrentQueue<string> Pending = new ConcurrentQueue<string>();
        public static int Count;

        public static void Start(string markersPath) {
            path = markersPath; stopping = false;
            GetAsyncKeyState(0x91); GetAsyncKeyState(0x13);
            thread = new Thread(Loop); thread.IsBackground = true; thread.Start();
        }
        public static void Stop() { stopping = true; if (thread != null) thread.Join(2000); }

        static void Loop() {
            bool scroll = false, pause = false;
            while (!stopping) {
                Check(0x91, "ScrollLock", "zanik", ref scroll);
                Check(0x13, "Pause", "powrot", ref pause);
                Thread.Sleep(20);
            }
        }

        static void Check(int vk, string key, string meaning, ref bool down) {
            short state = GetAsyncKeyState(vk);
            bool now = (state & 0x8000) != 0;
            bool since = (state & 1) != 0;
            if (!down && (now || since)) Write(key, meaning);
            down = now;
        }

        static void Write(string key, string meaning) {
            string utc = DateTime.UtcNow.ToString("o");
            string line = "{\"utc\":\"" + utc + "\",\"key\":\"" + key + "\",\"meaning\":\"" + meaning + "\",\"source\":\"GetAsyncKeyState\"}\n";
            for (int attempt = 0; attempt < 20; attempt++) {
                try { File.AppendAllText(path, line, new UTF8Encoding(false)); break; }
                catch (IOException) { Thread.Sleep(25); }
            }
            Interlocked.Increment(ref Count);
            Pending.Enqueue(key);
        }
    }

    // Variant c: the browser window of a process tree and the activation of WindowCommandExecutor.Activate over the
    // calls of Win32WindowApi (ShowWindowAsync, SetForegroundWindow, Alt with the MediaStation marker, AttachThreadInput,
    // SetWindowPos with SWP_ASYNCWINDOWPOS).
    public static class Win {
        delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PROCESSENTRY32 {
            public uint dwSize; public uint cntUsage; public uint th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID;
            public uint cntThreads; public uint th32ParentProcessID; public int pcPriClassBase; public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint attach, uint to, bool on);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public const string BrowserWindowClass = "Chrome_WidgetWin_1";

        public static string ClassOf(long hwnd) {
            StringBuilder name = new StringBuilder(256);
            int length = GetClassName(new IntPtr(hwnd), name, name.Capacity);
            return length > 0 ? name.ToString(0, length) : "";
        }

        // The root and all its descendants (WindowTreePicker.Descendants), cycle safe.
        public static HashSet<int> Tree(int rootPid) {
            Dictionary<int, List<int>> children = new Dictionary<int, List<int>>();
            IntPtr snapshot = CreateToolhelp32Snapshot(2, 0);
            if (snapshot != new IntPtr(-1)) {
                try {
                    PROCESSENTRY32 entry = new PROCESSENTRY32();
                    entry.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                    bool more = Process32FirstW(snapshot, ref entry);
                    while (more) {
                        int parent = (int)entry.th32ParentProcessID; int pid = (int)entry.th32ProcessID;
                        if (pid != parent) {
                            List<int> list;
                            if (!children.TryGetValue(parent, out list)) { list = new List<int>(); children[parent] = list; }
                            list.Add(pid);
                        }
                        more = Process32NextW(snapshot, ref entry);
                    }
                }
                finally { CloseHandle(snapshot); }
            }
            HashSet<int> tree = new HashSet<int>();
            Queue<int> queue = new Queue<int>();
            tree.Add(rootPid); queue.Enqueue(rootPid);
            while (queue.Count > 0) {
                List<int> list;
                if (!children.TryGetValue(queue.Dequeue(), out list)) continue;
                foreach (int child in list) { if (tree.Add(child)) queue.Enqueue(child); }
            }
            return tree;
        }

        // WindowTreePicker.Pick with BrowserWindowClass: the first visible top level window without owner in the tree; 0 if none.
        public static long FindBrowserWindow(int rootPid) {
            HashSet<int> tree = Tree(rootPid);
            long found = 0;
            EnumWindows(delegate (IntPtr hwnd, IntPtr lParam) {
                uint pid;
                if (GetWindowThreadProcessId(hwnd, out pid) == 0) return true;
                if (!IsWindowVisible(hwnd) || GetWindow(hwnd, 4) != IntPtr.Zero) return true;
                if (!tree.Contains((int)pid) || ClassOf(hwnd.ToInt64()) != BrowserWindowClass) return true;
                found = hwnd.ToInt64();
                return false;
            }, IntPtr.Zero);
            return found;
        }

        // "hwnd pid class" of the GA_ROOT of the foreground window, as Win32WindowApi.Describe.
        public static string Foreground() {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return "0 0 -";
            IntPtr root = GetAncestor(hwnd, 2);
            if (root == IntPtr.Zero) root = hwnd;
            uint pid;
            GetWindowThreadProcessId(root, out pid);
            return root.ToInt64() + " " + pid + " " + ClassOf(root.ToInt64());
        }

        public static int ForegroundPid() {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return 0;
            IntPtr root = GetAncestor(hwnd, 2);
            if (root == IntPtr.Zero) root = hwnd;
            uint pid;
            GetWindowThreadProcessId(root, out pid);
            return (int)pid;
        }

        // WindowCommandExecutor.Activate (without the wait for a posted minimize: nothing was minimized here). Returns the
        // steps taken and `result=<completed|ErrorCode>`.
        public static string Activate(long handle, long marker) {
            IntPtr hwnd = new IntPtr(handle);
            StringBuilder steps = new StringBuilder();
            if (!IsWindow(hwnd)) return "result=WindowNotFound";
            if (IsIconic(hwnd)) {
                steps.Append("restore; ");
                if (!ShowWindowAsync(hwnd, 9)) return steps + "result=Unexpected (ShowWindowAsync)";
                for (int i = 0; i < 10 && IsIconic(hwnd); i++) Thread.Sleep(50);
                if (IsIconic(hwnd)) return steps + "result=Unexpected (still iconic)";
            }
            string foreground = TakeForeground(hwnd, marker);
            steps.Append("foreground=" + foreground + "; ");
            if (foreground == "denied") return steps + "result=ForegroundDenied";
            if (ClassOf(handle).StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal)) {
                // SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS, insert after HWND_TOP.
                bool raised = SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010 | 0x4000);
                steps.Append("raise=" + raised + "; ");
                if (!raised) return steps + "result=Unexpected (raise)";
            }
            return steps + "result=completed";
        }

        // TakeForeground: direct, then Alt (down and up with the MediaStation injection marker) and a retry after 30 ms,
        // then AttachThreadInput to the foreground thread.
        static string TakeForeground(IntPtr hwnd, long marker) {
            if (SetForegroundWindow(hwnd)) return "direct";
            UIntPtr extra = new UIntPtr((ulong)marker);
            keybd_event(0x12, 0, 0, extra);
            keybd_event(0x12, 0, 2, extra);
            Thread.Sleep(30);
            if (SetForegroundWindow(hwnd)) return "alt";
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero) return SetForegroundWindow(hwnd) ? "attached" : "denied";
            uint pid;
            uint foregroundThread = GetWindowThreadProcessId(foreground, out pid);
            uint current = GetCurrentThreadId();
            if (foregroundThread == 0 || foregroundThread == current) return SetForegroundWindow(hwnd) ? "attached" : "denied";
            bool attached = AttachThreadInput(current, foregroundThread, true);
            try { return SetForegroundWindow(hwnd) ? "attached" : "denied"; }
            finally { if (attached) AttachThreadInput(current, foregroundThread, false); }
        }
    }

    // Variant d: one CDP session held for the whole trial, as the host holds it. Replies are matched by id; events are
    // written to a JSONL file; a main frame Page.frameNavigated sends Runtime.addBinding again (RefreshBindingAsync).
    public class CdpHold {
        System.Net.WebSockets.ClientWebSocket socket;
        Thread reader;
        readonly object sendGate = new object();
        readonly object replyGate = new object();
        readonly Dictionary<int, string> replies = new Dictionary<int, string>();
        int nextId;
        string logPath;
        string binding;
        public int Events;
        public int Rebinds;
        public string Closed = "";

        public void Connect(string url, string eventLog, string bindingName, int timeoutMs) {
            logPath = eventLog; binding = bindingName;
            socket = new System.Net.WebSockets.ClientWebSocket();
            socket.Options.Proxy = null;
            using (CancellationTokenSource cts = new CancellationTokenSource(timeoutMs)) {
                socket.ConnectAsync(new Uri(url), cts.Token).Wait();
            }
            reader = new Thread(Loop); reader.IsBackground = true; reader.Start();
        }

        public string Send(string method, string paramsJson, int timeoutMs) {
            int id = Interlocked.Increment(ref nextId);
            SendRaw(id, method, paramsJson);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            lock (replyGate) {
                while (!replies.ContainsKey(id)) {
                    int left = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (left <= 0 || Closed.Length > 0) throw new TimeoutException(method + ": no reply" + (Closed.Length > 0 ? " (" + Closed + ")" : ""));
                    Monitor.Wait(replyGate, Math.Min(left, 250));
                }
                string reply = replies[id]; replies.Remove(id);
                return reply;
            }
        }

        void SendRaw(int id, string method, string paramsJson) {
            string text = "{\"id\":" + id + ",\"method\":\"" + method + "\",\"params\":" + (string.IsNullOrEmpty(paramsJson) ? "{}" : paramsJson) + "}";
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            lock (sendGate) {
                socket.SendAsync(new ArraySegment<byte>(bytes), System.Net.WebSockets.WebSocketMessageType.Text, true, CancellationToken.None).Wait();
            }
        }

        public static int ReplyId(string message) {
            if (!message.StartsWith("{\"id\":", StringComparison.Ordinal)) return -1;
            int end = 6;
            while (end < message.Length && char.IsDigit(message[end])) end++;
            int id;
            return int.TryParse(message.Substring(6, end - 6), out id) ? id : -1;
        }

        public static string EventMethod(string message) {
            const string prefix = "{\"method\":\"";
            if (!message.StartsWith(prefix, StringComparison.Ordinal)) return "";
            int end = message.IndexOf('"', prefix.Length);
            return end < 0 ? "" : message.Substring(prefix.Length, end - prefix.Length);
        }

        // BrowserHost.IsMainFrame: a frame without parentId.
        public static bool IsMainFrameNavigated(string message) {
            return EventMethod(message) == "Page.frameNavigated" && message.IndexOf("\"parentId\"", StringComparison.Ordinal) < 0;
        }

        public static string Escape(string text) {
            StringBuilder sb = new StringBuilder(text.Length + 16);
            foreach (char c in text) {
                if (c == '"' || c == '\\') { sb.Append('\\'); sb.Append(c); }
                else if (c < ' ') sb.Append(' ');
                else if (c > '~') sb.Append("\\u" + ((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        void Log(string method, bool main, string message) {
            string detail = message.Length > 400 ? message.Substring(0, 400) + "..." : message;
            string line = "{\"utc\":\"" + DateTime.UtcNow.ToString("o") + "\",\"method\":\"" + Escape(method) + "\",\"mainFrame\":" + (main ? "true" : "false") + ",\"detail\":\"" + Escape(detail) + "\"}\n";
            try { File.AppendAllText(logPath, line, new UTF8Encoding(false)); } catch (IOException) { }
        }

        void Loop() {
            byte[] buffer = new byte[65536];
            try {
                while (socket.State == System.Net.WebSockets.WebSocketState.Open) {
                    MemoryStream stream = new MemoryStream();
                    System.Net.WebSockets.WebSocketReceiveResult received;
                    do {
                        received = socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).Result;
                        if (received.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) { Closed = "closed by the browser"; break; }
                        stream.Write(buffer, 0, received.Count);
                    } while (!received.EndOfMessage);
                    if (Closed.Length > 0) break;
                    string message = Encoding.UTF8.GetString(stream.ToArray());
                    int id = ReplyId(message);
                    if (id >= 0) {
                        lock (replyGate) { replies[id] = message; Monitor.PulseAll(replyGate); }
                        continue;
                    }
                    Interlocked.Increment(ref Events);
                    bool main = IsMainFrameNavigated(message);
                    Log(EventMethod(message), main, message);
                    if (main) {
                        Interlocked.Increment(ref Rebinds);
                        try { SendRaw(Interlocked.Increment(ref nextId), "Runtime.addBinding", "{\"name\":\"" + binding + "\"}"); }
                        catch (Exception e) { Log("bug23.rebindFailed", true, e.Message); }
                    }
                }
            }
            catch (Exception e) { if (Closed.Length == 0) Closed = "receive failed: " + e.GetBaseException().Message; }
            if (Closed.Length == 0) Closed = "socket " + socket.State;
            lock (replyGate) { Monitor.PulseAll(replyGate); }
            Log("bug23.closed", false, Closed);
        }

        public void Close() {
            if (socket == null) return;
            try {
                if (socket.State == System.Net.WebSockets.WebSocketState.Open) {
                    using (CancellationTokenSource cts = new CancellationTokenSource(3000)) {
                        socket.CloseOutputAsync(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, "", cts.Token).Wait();
                    }
                }
            }
            catch (Exception) { }
            if (reader != null) reader.Join(3000);
            try { socket.Abort(); socket.Dispose(); } catch (Exception) { }
        }
    }
}
'@
}

# ---------------------------------------------------------------------------------------------------------------------
# Pure helpers (the -SelfTest covers them).
# ---------------------------------------------------------------------------------------------------------------------

function ConvertTo-UtcTime {
    # ISO text, DateTime (ConvertFrom-Json of PowerShell 7 makes one) or DateTimeOffset; $null when it is none of them.
    param([object]$Value)
    if ($null -eq $Value) { return $null }
    if ($Value -is [DateTimeOffset]) { return $Value.ToUniversalTime() }
    if ($Value -is [DateTime]) {
        if ($Value.Kind -eq [DateTimeKind]::Unspecified) { $Value = [DateTime]::SpecifyKind($Value, [DateTimeKind]::Utc) }
        return ([DateTimeOffset]$Value).ToUniversalTime()
    }
    $parsed = [DateTimeOffset]::MinValue
    if ([DateTimeOffset]::TryParse([string]$Value, $script:Inv, [System.Globalization.DateTimeStyles]::AssumeUniversal, [ref]$parsed)) { return $parsed.ToUniversalTime() }
    return $null
}

function Format-Utc {
    param([object]$Time)
    $t = ConvertTo-UtcTime $Time
    if ($null -eq $t) { return '?' }
    return $t.ToString('HH:mm:ss.fff', $script:Inv) + 'Z'
}

function Read-SharedText {
    # MediaStation and the agent keep their files open; read without locking them.
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return '' }
    $stream = [System.IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
    try { return (New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)).ReadToEnd() } finally { $stream.Dispose() }
}

function Read-Jsonl {
    # Parsed records with a `_utc` property taken from `utc` or `ts`; broken lines are skipped.
    param([string]$Path)
    $result = New-Object System.Collections.Generic.List[object]
    foreach ($line in ((Read-SharedText -Path $Path) -split "`n")) {
        if ($line.Trim().Length -eq 0) { continue }
        try { $record = $line | ConvertFrom-Json } catch { continue }
        $time = $null
        if ($line -match '"(?:utc|ts)":"([^"]+)"') { $time = ConvertTo-UtcTime $Matches[1] }
        $record | Add-Member -NotePropertyName _utc -NotePropertyValue $time -Force
        $record | Add-Member -NotePropertyName _line -NotePropertyValue $line.Trim() -Force
        $result.Add($record)
    }
    return , $result.ToArray()
}

function Select-Window {
    # The items whose `_utc` lies in [From, To], both ends included.
    param([object[]]$Items, [DateTimeOffset]$From, [DateTimeOffset]$To)
    return , @($Items | Where-Object { $null -ne $_._utc -and $_._utc -ge $From -and $_._utc -le $To })
}

function Select-AroundMarker {
    param([object[]]$Items, [DateTimeOffset]$At, [int]$Window = $script:WindowSeconds)
    return , (Select-Window -Items $Items -From $At.AddSeconds(-$Window) -To $At.AddSeconds($Window))
}

function Get-OutputTechnologyName {
    param([object]$Value)
    $key = [string]$Value
    if ($script:OutputTechnology.ContainsKey($key)) { return $script:OutputTechnology[$key] }
    return $key
}

function Get-SampleSignature {
    # What a mode change means here: number of paths, query result, and per path the monitor, connection, sizes,
    # refresh, availability, HDR and bits per colour; plus the WMI active flags.
    param([object]$Sample)
    if ($null -eq $Sample) { return '' }
    $parts = New-Object System.Collections.Generic.List[string]
    $parts.Add(('rc={0}' -f $Sample.rc))
    $paths = @($Sample.paths)
    $parts.Add(('paths={0}' -f $paths.Count))
    foreach ($p in $paths) {
        $parts.Add([string]::Format($script:Inv, '{0}|{1}|{2}x{3}|{4}x{5}|{6:0.00}Hz|avail={7}|hdr={8}/{9}|bpc={10}', $p.name, (Get-OutputTechnologyName $p.tech),
            $p.w, $p.h, $p.aw, $p.ah, [double]$p.hz, $p.avail, $p.hdrS, $p.hdrE, $p.bpc))
    }
    foreach ($m in @($Sample.wmi)) { $parts.Add(('wmi:{0}={1}' -f $m.inst, $m.active)) }
    if ($Sample.wmiError) { $parts.Add('wmiError') }
    return ($parts -join '; ')
}

function Find-ModeChanges {
    # One entry per sample whose signature differs from the one before it (time ordered).
    param([object[]]$Samples)
    $changes = New-Object System.Collections.Generic.List[object]
    $previous = $null
    foreach ($sample in @($Samples | Sort-Object _utc)) {
        $signature = Get-SampleSignature $sample
        if ($null -ne $previous -and $signature -ne $previous.signature) {
            $changes.Add([pscustomobject]@{ _utc = $sample._utc; before = $previous.signature; after = $signature; gapSeconds = [math]::Round(($sample._utc - $previous.utc).TotalSeconds, 1) })
        }
        $previous = @{ signature = $signature; utc = $sample._utc }
    }
    return , $changes.ToArray()
}

function Split-ExtraArgs {
    # `powershell -File` passes one string per parameter, so the extra Edge flags come space separated. The items go to
    # the pipeline one by one: callers wrap the call in @() for an array (an empty one without flags).
    param([string[]]$Values)
    return @($Values | ForEach-Object { ([string]$_) -split '\s+' } | Where-Object { $_.Length -gt 0 })
}

function Get-BuildArguments {
    # BrowserLaunch.BuildArguments(profileDir, cdpPort) item by item: profile, CDP port, no first run, no default browser
    # check, autoplay, --kiosk, InitialUrl last.
    param([string]$UserDataDir, [int]$Port)
    return , @("--user-data-dir=$UserDataDir", "--remote-debugging-port=$Port", '--no-first-run', '--no-default-browser-check',
        '--autoplay-policy=no-user-gesture-required', '--kiosk', $script:InitialUrl)
}

function Get-EdgeArguments {
    # Variants b, c, d: BuildArguments with -Url in place of InitialUrl (the last item), --log-file and the extra flags
    # between the flags and the URL. Without -Url, -LogFile and -Extra the result is BuildArguments itself.
    param([string]$UserDataDir, [int]$Port, [string]$LogFile = '', [string[]]$Extra = @(), [string]$Url = '')
    $build = Get-BuildArguments -UserDataDir $UserDataDir -Port $Port
    $list = New-Object System.Collections.Generic.List[string]
    for ($i = 0; $i -lt $build.Count - 1; $i++) { $list.Add($build[$i]) }
    if ($LogFile.Length -gt 0) { $list.Add("--log-file=$LogFile") }
    foreach ($item in (Split-ExtraArgs $Extra)) { $list.Add($item) }
    $list.Add($(if ($Url.Length -gt 0) { $Url } else { $build[-1] }))
    return , $list.ToArray()
}

function New-InitScript {
    # BrowserLaunch.BuildInitScript: the runtime.js bundle verbatim in a function with the JSON config as its parameter.
    # The config is written by hand in the key order and form of System.Text.Json (null without quotes); its values are
    # plain ASCII names, which JsonSerializer does not escape.
    param([string]$RuntimeSource, [string]$Service, [object]$DriverVersion, [string]$Pointer = 'blocked')
    $version = if ($null -eq $DriverVersion) { 'null' } else { '"' + [string]$DriverVersion + '"' }
    $config = '{{"binding":"{0}","deliverEvent":"{1}","service":"{2}","driverVersion":{3},"pointer":"{4}"}}' -f $script:BindingName, $script:DeliverEventName, $Service, $version, $Pointer
    return ('(function ({0}) {{' -f $script:PageConfigParameter) + "`n" + $RuntimeSource + "`n" + '})(' + $config + ');'
}

function Resolve-TrialKind {
    # -Trial and -ArmCold kinds to variant and start type; `error` names what is wrong.
    param([string]$Mode, [string]$Value)
    $map = @{ 'a-warm' = @('a', 'warm'); 'a-wake' = @('a', 'wake'); 'b' = @('b', 'warm'); 'c' = @('c', 'warm'); 'd' = @('d', 'warm') }
    if ($Mode -eq 'ArmCold') {
        $variant = if ($Value -eq 'a-cold') { 'a' } else { $Value }
        if (@('a', 'b', 'c', 'd') -notcontains $variant) { return [pscustomobject]@{ error = "-ArmCold needs -Kind a, b, c or d (got '$Value')" } }
        return [pscustomobject]@{ variant = $variant; start = 'cold'; kind = $(if ($variant -eq 'a') { 'a-cold' } else { $variant }); error = '' }
    }
    if ($Value -eq 'a-cold' -or $Value -eq 'a') { return [pscustomobject]@{ error = 'a cold trial is armed with -ArmCold -Kind a -Number n and starts after the restart; -Trial takes a-warm, a-wake, b, c or d' } }
    if (-not $map.ContainsKey($Value)) { return [pscustomobject]@{ error = "-Trial needs -Kind a-warm, a-wake, b, c or d (got '$Value')" } }
    return [pscustomobject]@{ variant = $map[$Value][0]; start = $map[$Value][1]; kind = $Value; error = '' }
}

function Test-TrialPreconditions {
    # '' when trial of the variant and start type can start in the machine state; else the reason (exit code 2).
    # State: msRunning, msForeground (the foreground window is MediaStation's), profileBusy, portBusy, edgeExe, msExe
    # (exists), runtime (runtime.js read for d), extra (number of -ExtraEdgeArgs items).
    param([string]$Variant, [string]$Start, [hashtable]$State)
    if ($Variant -eq 'a' -and $State.extra -gt 0) { return '-ExtraEdgeArgs only for b, c and d: MediaStation starts its Edge with BuildArguments alone' }
    if ($Variant -eq 'a') {
        if ($Start -eq 'cold') {
            if ($State.msRunning) { return 'MediaStation already runs (a cold trial starts it)' }
            if (-not $State.msExe) { return 'no MediaStation.exe (publish of Release)' }
            return ''
        }
        if (-not $State.msRunning) { return "MediaStation is not running (a-$Start needs it running)" }
        if ($Start -eq 'warm' -and $State.profileBusy) { return 'a browser already runs on the Netflix profile (a-warm needs Netflix closed)' }
        return ''
    }
    if ($Variant -eq 'c') {
        if ($Start -eq 'cold') { if ($State.msRunning) { return 'MediaStation already runs (a cold trial of c starts it)' }; if (-not $State.msExe) { return 'no MediaStation.exe (publish of Release)' } }
        elseif (-not $State.msRunning) { return 'MediaStation is not running (c needs it running with the shell in the foreground)' }
        elseif (-not $State.msForeground) { return 'the MediaStation shell is not in the foreground (c needs it there)' }
    }
    elseif ($State.msRunning) { return "MediaStation runs: close it for a trial of $Variant" }
    if ($Variant -eq 'd' -and -not $State.runtime) { return 'no page\runtime.js next to MediaStation.exe (d needs it for the page script)' }
    if ($State.profileBusy) { return 'profile in use: a browser already runs on the Netflix profile' }
    if ($State.portBusy) { return "port $CdpPort is in use" }
    if (-not $State.edgeExe) { return 'msedge.exe not found' }
    return ''
}

function Join-CommandLine {
    param([string[]]$Arguments)
    return (@($Arguments | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' ')
}

function Get-ProductEdgeArguments {
    # BuildArguments of BrowserLaunch.cs evaluated from its source for a profile and port: each item of the collection
    # expression is a string literal, ProfileArgument(profileDir), DebuggingPortArgument(cdpPort) or InitialUrl. An item
    # of another form gives `?<item>`, so a change there shows up in -SelfTest. $null without the source file.
    param([string]$SourcePath, [string]$UserDataDir, [int]$Port)
    if (-not (Test-Path -LiteralPath $SourcePath)) { return $null }
    $text = [System.IO.File]::ReadAllText($SourcePath)
    $initial = [regex]::Match($text, 'const string InitialUrl = "([^"]*)";')
    $match = [regex]::Match($text, 'BuildArguments\(string profileDir, int cdpPort\)[\s\S]*?return\s*\[([\s\S]*?)\];')
    if (-not $match.Success) { return , @('?no BuildArguments') }
    $items = New-Object System.Collections.Generic.List[string]
    foreach ($raw in ($match.Groups[1].Value -split ',')) {
        $item = $raw.Trim()
        if ($item.Length -eq 0) { continue }
        if ($item -match '^"([^"]*)"$') { $items.Add($Matches[1]) }
        elseif ($item -eq 'ProfileArgument(profileDir)') { $items.Add("--user-data-dir=$UserDataDir") }
        elseif ($item -eq 'DebuggingPortArgument(cdpPort)') { $items.Add("--remote-debugging-port=$Port") }
        elseif ($item -eq 'InitialUrl' -and $initial.Success) { $items.Add($initial.Groups[1].Value) }
        else { $items.Add("?$item") }
    }
    return , $items.ToArray()
}

function Get-ProductInitScriptShape {
    # The pieces of BuildInitScript and the page constants in the source, for -SelfTest: the template line, the config
    # keys in order, PageConfigParameter, BindingName and DeliverEventName. $null without the source files.
    param([string]$LaunchPath, [string]$MessagesPath)
    if (-not (Test-Path -LiteralPath $LaunchPath) -or -not (Test-Path -LiteralPath $MessagesPath)) { return $null }
    $launch = [System.IO.File]::ReadAllText($LaunchPath)
    $messages = [System.IO.File]::ReadAllText($MessagesPath)
    $body = [regex]::Match($launch, 'public static string BuildInitScript\([\s\S]*?\n    \}')
    $template = [regex]::Match($body.Value, 'return (\$"[^\r\n]*");')
    $keys = @([regex]::Matches($body.Value, '\["(\w+)"\] =') | ForEach-Object { $_.Groups[1].Value })
    $first = { param([string]$Text, [string]$Pattern) $m = [regex]::Match($Text, $Pattern); if ($m.Success) { $m.Groups[1].Value } else { '' } }
    return [pscustomobject]@{
        template = $(if ($template.Success) { $template.Groups[1].Value } else { '' })
        keys = ($keys -join ',')
        pageConfigParameter = (& $first $launch 'const string PageConfigParameter = "([^"]+)"')
        bindingName = (& $first $messages 'const string BindingName = "([^"]+)"')
        deliverEventName = (& $first $messages 'const string DeliverEventName = "([^"]+)"')
        pointerAllowed = ($body.Value -match 'pointer == PointerPolicy\.Allowed \? "allowed" : "blocked"')
    }
}

function ConvertFrom-EdgeLogLine {
    # Chromium prefix [pid:tid:MMDD/HHMMSS.fff(fff):LEVEL:...] in local time, without a year.
    param([string]$Line, [int]$Year)
    if ($Line -notmatch '^\[\d+:\d+:(\d{2})(\d{2})/(\d{2})(\d{2})(\d{2})\.(\d{3})\d*:') { return $null }
    try {
        $local = New-Object DateTime($Year, [int]$Matches[1], [int]$Matches[2], [int]$Matches[3], [int]$Matches[4], [int]$Matches[5], [int]$Matches[6], ([DateTimeKind]::Local))
        return ([DateTimeOffset]$local).ToUniversalTime()
    }
    catch { return $null }
}

function Read-EdgeLog {
    # Lines with `_utc`; a continuation line gets the time of the line before it.
    param([string]$Path, [int]$Year)
    $result = New-Object System.Collections.Generic.List[object]
    $last = $null
    foreach ($line in ((Read-SharedText -Path $Path) -split "`r?`n")) {
        if ($line.Length -eq 0) { continue }
        $time = ConvertFrom-EdgeLogLine -Line $line -Year $Year
        if ($null -ne $time) { $last = $time }
        $result.Add([pscustomobject]@{ _utc = $last; _line = $line })
    }
    return , $result.ToArray()
}

function Test-KeyEntry {
    param([object]$Entry)
    if ($script:KeyMessages -contains [string]$Entry.msg) { return $true }
    return ([string]$Entry.msg -eq 'windowCommand' -and [string]$Entry.data.type -eq 'ActivateWindow')
}

function Format-LogEntry {
    param([object]$Entry)
    $data = ''
    if ($null -ne $Entry.data) { $data = ($Entry.data | ConvertTo-Json -Compress -Depth 6) }
    if ($data.Length -gt 300) { $data = $data.Substring(0, 300) + '...' }
    return ('{0} {1} {2} {3}' -f (Format-Utc $Entry._utc), $Entry.level, $Entry.msg, $data)
}

function Test-AgentStatus {
    # '' when the monitoring works: a status that is ready, a fresh heartbeat and a live agent process.
    param([object]$Status, [DateTimeOffset]$Now, [scriptblock]$IsAlive)
    if ($null -eq $Status) { return 'no agent-status.json: run -Install' }
    if ($Status.stopped) { return 'the agent has stopped' }
    if (-not $Status.ready) { return 'the agent is not ready yet' }
    $beat = ConvertTo-UtcTime $Status.heartbeatUtc
    if ($null -eq $beat) { return 'agent-status.json has no heartbeat' }
    $age = ($Now - $beat).TotalSeconds
    if ($age -gt $script:HeartbeatMaxSeconds) { return ('the agent heartbeat is {0:0} s old' -f $age) }
    if (-not (& $IsAlive ([int]$Status.pid))) { return ('the agent pid {0} is not running' -f $Status.pid) }
    return ''
}

function Test-WprSavePath {
    # The elevated agent writes the trace only to an .etl file inside its wpr folder: the command comes from a folder the
    # user can write.
    param([string]$Path, [string]$WprDir)
    if ([string]::IsNullOrWhiteSpace($Path)) { return $false }
    try { $full = [System.IO.Path]::GetFullPath($Path); $dir = [System.IO.Path]::GetFullPath($WprDir).TrimEnd('\') + '\' } catch { return $false }
    return $full.StartsWith($dir, [StringComparison]::OrdinalIgnoreCase) -and $full.EndsWith('.etl', [StringComparison]::OrdinalIgnoreCase) -and $full.Length -gt ($dir.Length + 4)
}

function Test-UsesProfile {
    # As BrowserLaunch.CommandLineMatchesProfile: quotes ignored, trailing slashes allowed, then end or white space.
    param([string]$CommandLine, [string]$Dir)
    if ([string]::IsNullOrEmpty($CommandLine)) { return $false }
    $line = $CommandLine.Replace('"', '')
    $needle = '--user-data-dir=' + $Dir.TrimEnd('\', '/')
    $i = $line.IndexOf($needle, [StringComparison]::OrdinalIgnoreCase)
    while ($i -ge 0) {
        $end = $i + $needle.Length
        while ($end -lt $line.Length -and ($line[$end] -eq '\' -or $line[$end] -eq '/')) { $end++ }
        if ($end -ge $line.Length -or [char]::IsWhiteSpace($line[$end])) { return $true }
        $i = $line.IndexOf($needle, $i + 1, [StringComparison]::OrdinalIgnoreCase)
    }
    return $false
}

# ---------------------------------------------------------------------------------------------------------------------
# Paths and records.
# ---------------------------------------------------------------------------------------------------------------------

function Get-Paths {
    param([string]$Base)
    return @{
        Root = $Base
        Cmd = (Join-Path $Base 'cmd')
        Wpr = (Join-Path $Base 'wpr')
        Status = (Join-Path $Base 'agent-status.json')
        AgentLog = (Join-Path $Base 'agent.log')
        Markers = (Join-Path $Base 'markers.jsonl')
        Trials = (Join-Path $Base 'trials.jsonl')
        Arm = (Join-Path (Join-Path $Base 'cmd') 'arm-cold.json')
    }
}

function Get-SamplesPath {
    param([string]$Base, [DateTimeOffset]$Utc)
    return (Join-Path $Base ('samples-{0}.jsonl' -f $Utc.UtcDateTime.ToString('yyyyMMdd', $script:Inv)))
}

function Read-Samples {
    # Samples of [From, To] from the daily files the range touches.
    param([string]$Base, [DateTimeOffset]$From, [DateTimeOffset]$To)
    $all = New-Object System.Collections.Generic.List[object]
    $day = $From.UtcDateTime.Date
    while ($day -le $To.UtcDateTime.Date) {
        $path = Get-SamplesPath -Base $Base -Utc ([DateTimeOffset]::new($day, [TimeSpan]::Zero))
        foreach ($s in (Read-Jsonl -Path $path)) { $all.Add($s) }
        $day = $day.AddDays(1)
    }
    return , (Select-Window -Items $all.ToArray() -From $From -To $To)
}

function Read-MediaStationLog {
    # Lines of [From, To] from the mediastation-<date>.jsonl files of the range (and the day before, for UTC midnights).
    param([string]$Dir, [DateTimeOffset]$From, [DateTimeOffset]$To)
    $all = New-Object System.Collections.Generic.List[object]
    if (-not (Test-Path -LiteralPath $Dir)) { return , @() }
    $first = $From.UtcDateTime.Date.AddDays(-1); $last = $To.UtcDateTime.Date.AddDays(1)
    foreach ($file in @(Get-ChildItem -LiteralPath $Dir -Filter 'mediastation-*.jsonl' | Sort-Object Name)) {
        if ($file.Name -notmatch '^mediastation-(\d{4}-\d{2}-\d{2})') { continue }
        $date = [DateTime]::ParseExact($Matches[1], 'yyyy-MM-dd', $script:Inv)
        if ($date -lt $first -or $date -gt $last) { continue }
        foreach ($e in (Read-Jsonl -Path $file.FullName)) { $all.Add($e) }
    }
    return , (Select-Window -Items $all.ToArray() -From $From -To $To)
}

function Read-WindowsEvents {
    # Events of [From, To] from $script:EventLogs, as records with `_utc`; unreadable logs are named in `skipped`.
    param([DateTimeOffset]$From, [DateTimeOffset]$To)
    if ($null -ne $script:EventReader) { return (& $script:EventReader $From $To) }
    $events = New-Object System.Collections.Generic.List[object]
    $skipped = New-Object System.Collections.Generic.List[string]
    foreach ($log in $script:EventLogs) {
        try {
            $found = @(Get-WinEvent -FilterHashtable @{ LogName = $log; StartTime = $From.LocalDateTime; EndTime = $To.LocalDateTime } -ErrorAction Stop)
        }
        catch {
            if ($_.FullyQualifiedErrorId -notlike 'NoMatchingEventsFound*') { $skipped.Add($log) }
            continue
        }
        foreach ($e in $found) {
            $message = ''
            try { $message = ([string]$e.Message) -replace '\s+', ' ' } catch { }
            if ($message.Length -gt 300) { $message = $message.Substring(0, 300) + '...' }
            $events.Add([pscustomobject]@{ _utc = ([DateTimeOffset]$e.TimeCreated).ToUniversalTime(); utc = ([DateTimeOffset]$e.TimeCreated).ToUniversalTime().ToString('o')
                log = $log; provider = $e.ProviderName; id = $e.Id; level = $e.LevelDisplayName; message = $message })
        }
    }
    return [pscustomobject]@{ events = @($events | Sort-Object _utc); skipped = @($skipped) }
}

function Get-Trial {
    # start and stop record of trial n, and the window in which its markers count: from 30 s before the start (a cold
    # start shows the symptom at logon) to 120 s after the stop (the picture may come back late), clipped to the
    # neighbouring trials.
    param([string]$TrialsPath, [int]$TrialNumber)
    $records = Read-Jsonl -Path $TrialsPath
    $start = @($records | Where-Object { $_.event -eq 'start' -and [int]$_.number -eq $TrialNumber }) | Select-Object -Last 1
    if ($null -eq $start) { return $null }
    $stop = @($records | Where-Object { $_.event -eq 'stop' -and [int]$_.number -eq $TrialNumber }) | Select-Object -Last 1
    $end = if ($null -ne $stop) { $stop._utc } else { $start._utc.AddSeconds([int]$start.seconds) }
    $from = $start._utc.AddSeconds(-30); $to = $end.AddSeconds(120)
    foreach ($other in @($records | Where-Object { $_.event -eq 'start' -and [int]$_.number -ne $TrialNumber -and $null -ne $_._utc })) {
        if ($other._utc -gt $start._utc -and $other._utc -lt $to) { $to = $other._utc }
    }
    foreach ($other in @($records | Where-Object { $_.event -eq 'stop' -and [int]$_.number -ne $TrialNumber -and $null -ne $_._utc })) {
        if ($other._utc -lt $start._utc -and $other._utc -gt $from) { $from = $other._utc }
    }
    $steps = @($records | Where-Object { $_.event -eq 'step' -and [int]$_.number -eq $TrialNumber -and $null -ne $_._utc -and $_._utc -ge $start._utc })
    return [pscustomobject]@{ start = $start; stop = $stop; steps = $steps; begin = $start._utc; end = $end; markerFrom = $from; markerTo = $to }
}

function Write-AtomicJson {
    param([object]$Record, [string]$Path)
    $tmp = $Path + '.tmp'
    [System.IO.File]::WriteAllText($tmp, ($Record | ConvertTo-Json -Compress -Depth 8), $script:Utf8)
    if (Test-Path -LiteralPath $Path) { [System.IO.File]::Replace($tmp, $Path, [NullString]::Value) } else { [System.IO.File]::Move($tmp, $Path) }
}

function Read-JsonFile {
    param([string]$Path)
    for ($attempt = 0; $attempt -lt 5; $attempt++) {
        try { if (Test-Path -LiteralPath $Path) { return ([System.IO.File]::ReadAllText($Path) | ConvertFrom-Json) } else { return $null } }
        catch { Start-Sleep -Milliseconds 100 }
    }
    return $null
}

# ---------------------------------------------------------------------------------------------------------------------
# Report.
# ---------------------------------------------------------------------------------------------------------------------

function Format-TrialReport {
    # The trial header, mode changes, key MediaStation entries and markers; with -Fragments also +-10 s of every source
    # around each marker.
    param([object]$TrialInfo, [hashtable]$Paths, [string]$MediaStationLogs, [switch]$Fragments)
    $out = New-Object System.Collections.Generic.List[string]
    $start = $TrialInfo.start
    $kind = [string]$start.kind
    $beginText = $TrialInfo.begin.ToString('yyyy-MM-dd HH:mm:ss', $script:Inv) + 'Z'
    $out.Add(('Trial {0} ({1}, variant {2}, start {3}) {4} .. {5} on {6}' -f $start.number, $kind, $start.variant, $start.start, $beginText, (Format-Utc $TrialInfo.end), $start.computer))
    if ($null -eq $TrialInfo.stop) { $out.Add('  no stop record: the trial did not finish') }
    elseif ($TrialInfo.stop.failed) { $out.Add(('  FAILED (exit 2): {0}' -f $TrialInfo.stop.failed)) }
    foreach ($step in @($TrialInfo.steps)) { $out.Add(('  step {0} {1}: {2}' -f (Format-Utc $step._utc), $step.step, $step.detail)) }
    if ($null -ne $start.boot) { $out.Add(('  boot: last {0}, type {1} ({2}), fast startup {3}' -f $start.boot.lastBootUtc, $start.boot.bootType, $start.boot.bootTypeName, $start.boot.hiberboot)) }
    if ($null -ne $start.startupBoost) { $out.Add(('  Edge startup boost: run entry {0}, policy {1}, boost processes {2}' -f ([bool]$start.startupBoost.runEntry), $start.startupBoost.policy, $start.startupBoost.boostProcesses)) }
    if ($null -ne $start.wpr) { $out.Add(('  WPR start: ok {0} {1}' -f $start.wpr.ok, $start.wpr.output)) }
    if ($null -ne $start.edge) { $out.Add(('  Edge: {0}' -f $start.edge.commandLine)) }
    if ($null -ne $TrialInfo.stop -and $null -ne $TrialInfo.stop.files) {
        foreach ($p in $TrialInfo.stop.files.PSObject.Properties) { $out.Add(('  file {0}: {1}' -f $p.Name, (@($p.Value) -join ', '))) }
        foreach ($problem in @($TrialInfo.stop.problems)) { if ($problem) { $out.Add("  problem: $problem") } }
    }

    $samples = Read-Samples -Base $Paths.Root -From $TrialInfo.markerFrom -To $TrialInfo.markerTo
    $changes = Find-ModeChanges -Samples $samples
    $out.Add(('Samples {0} in {1} .. {2}; mode changes {3}' -f $samples.Count, (Format-Utc $TrialInfo.markerFrom), (Format-Utc $TrialInfo.markerTo), $changes.Count))
    foreach ($c in $changes) { $out.Add(('  {0} after {1} s: {2}  ->  {3}' -f (Format-Utc $c._utc), $c.gapSeconds, $c.before, $c.after)) }
    if ($samples.Count -gt 0) { $out.Add(('  first: {0}' -f (Get-SampleSignature $samples[0]))) }

    $log = Read-MediaStationLog -Dir $MediaStationLogs -From $TrialInfo.markerFrom -To $TrialInfo.markerTo
    $key = @($log | Where-Object { Test-KeyEntry $_ })
    $out.Add(('MediaStation: {0} lines, key entries {1}' -f $log.Count, $key.Count))
    foreach ($e in $key) { $out.Add('  ' + (Format-LogEntry $e)) }

    $markers = Select-Window -Items (Read-Jsonl -Path $Paths.Markers) -From $TrialInfo.markerFrom -To $TrialInfo.markerTo
    $out.Add(('Markers {0}' -f $markers.Count))
    foreach ($m in $markers) { $out.Add(('  {0} ({1} local) {2} = {3}' -f (Format-Utc $m._utc), $m._utc.ToLocalTime().ToString('HH:mm:ss', $script:Inv), $m.key, $m.meaning)) }
    if (-not $Fragments) { return , $out.ToArray() }

    $edgeLines = @()
    $edgeLog = Join-Path $Paths.Root ('trial-{0}-edge.log' -f $start.number)
    if (Test-Path -LiteralPath $edgeLog) { $edgeLines = Read-EdgeLog -Path $edgeLog -Year $TrialInfo.begin.ToLocalTime().Year }
    $cdpEvents = Read-Jsonl -Path (Join-Path $Paths.Root ('trial-{0}-cdp.jsonl' -f $start.number))
    $trialSteps = @($TrialInfo.steps)
    $wprFile = Join-Path $Paths.Wpr ('trial-{0}.etl' -f $start.number)
    $index = 0
    foreach ($m in $markers) {
        $index++
        $at = $m._utc
        $out.Add('')
        $out.Add(('== Marker {0}: {1} ({2}) at {3}, window {4} .. {5} ==' -f $index, $m.key, $m.meaning, (Format-Utc $at), (Format-Utc $at.AddSeconds(-$script:WindowSeconds)), (Format-Utc $at.AddSeconds($script:WindowSeconds))))
        $out.Add('  samples:')
        foreach ($s in (Select-AroundMarker -Items $samples -At $at)) { $out.Add(('    {0} {1}' -f (Format-Utc $s._utc), (Get-SampleSignature $s))) }
        foreach ($c in (Select-AroundMarker -Items $changes -At $at)) { $out.Add(('    MODE CHANGE {0}: {1} -> {2}' -f (Format-Utc $c._utc), $c.before, $c.after)) }
        $out.Add('  markers:')
        foreach ($other in (Select-AroundMarker -Items $markers -At $at)) { $out.Add(('    {0} {1}' -f (Format-Utc $other._utc), $other.key)) }
        $out.Add('  mediastation:')
        foreach ($e in (Select-AroundMarker -Items $log -At $at)) { $out.Add('    ' + (Format-LogEntry $e)) }
        $events = Read-WindowsEvents -From $at.AddSeconds(-$script:WindowSeconds) -To $at.AddSeconds($script:WindowSeconds)
        $out.Add(('  windows events (skipped logs: {0}):' -f (@($events.skipped) -join ', ')))
        foreach ($e in @($events.events)) { $out.Add(('    {0} {1} {2} {3} {4}: {5}' -f (Format-Utc $e._utc), $e.log, $e.provider, $e.id, $e.level, $e.message)) }
        if ($edgeLines.Count -gt 0) {
            $out.Add('  edge log:')
            foreach ($l in (Select-AroundMarker -Items $edgeLines -At $at)) { $out.Add('    ' + $l._line) }
        }
        if ($trialSteps.Count -gt 0) {
            $out.Add('  trial steps:')
            foreach ($s in (Select-AroundMarker -Items $trialSteps -At $at)) { $out.Add(('    {0} {1}: {2}' -f (Format-Utc $s._utc), $s.step, $s.detail)) }
        }
        if ($cdpEvents.Count -gt 0) {
            $out.Add('  cdp events:')
            foreach ($e in (Select-AroundMarker -Items $cdpEvents -At $at)) { $out.Add(('    {0} {1}{2}' -f (Format-Utc $e._utc), $e.method, $(if ($e.mainFrame) { ' (main frame)' } else { '' }))) }
        }
        $out.Add(('  wpr: {0} (marker bug23-{1} near {2})' -f $wprFile, $m.key, (Format-Utc $at)))
    }
    return , $out.ToArray()
}

function Invoke-Report {
    param([hashtable]$Paths, [int]$TrialNumber, [string]$MediaStationLogs)
    $info = Get-Trial -TrialsPath $Paths.Trials -TrialNumber $TrialNumber
    if ($null -eq $info) { Write-Host "no files of trial $TrialNumber in $($Paths.Trials)"; return 1 }
    $lines = Format-TrialReport -TrialInfo $info -Paths $Paths -MediaStationLogs $MediaStationLogs -Fragments
    $reportPath = Join-Path $Paths.Root ('report-{0}.txt' -f $TrialNumber)
    [System.IO.File]::WriteAllLines($reportPath, [string[]]$lines, $script:Utf8)
    foreach ($line in $lines) { Write-Host $line }
    Write-Host "report: $reportPath"
    return 0
}

# ---------------------------------------------------------------------------------------------------------------------
# Machine state.
# ---------------------------------------------------------------------------------------------------------------------

function Test-Elevated {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Get-BootInfo {
    $info = [ordered]@{ lastBootUtc = $null; bootType = $null; bootTypeName = $null; hiberboot = $null }
    try { $info.lastBootUtc = ([DateTimeOffset](Get-CimInstance Win32_OperatingSystem).LastBootUpTime).ToUniversalTime().ToString('o') } catch { }
    try {
        $event = Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-Kernel-Boot'; Id = 27 } -MaxEvents 1 -ErrorAction Stop
        $info.bootType = [int]$event.Properties[0].Value
        $info.bootTypeName = switch ($info.bootType) { 0 { 'cold' } 1 { 'fastStartup' } 2 { 'hibernateResume' } default { 'other' } }
    }
    catch { }
    try { $info.hiberboot = [int](Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power' -ErrorAction Stop).HiberbootEnabled } catch { }
    return $info
}

function Get-EdgeProcesses {
    try { return @(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" -ErrorAction Stop) } catch { return @() }
}

function Get-StartupBoostState {
    $run = $null
    try {
        $key = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction Stop
        foreach ($p in $key.PSObject.Properties) { if ([string]$p.Value -match 'msedge\.exe.*--win-session-start') { $run = [string]$p.Value } }
    }
    catch { }
    $policy = $null
    try { $policy = (Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Edge' -ErrorAction Stop).StartupBoostEnabled } catch { }
    $boost = @(Get-EdgeProcesses | Where-Object { [string]$_.CommandLine -match '--no-startup-window' }).Count
    return [ordered]@{ runEntry = $run; policy = $policy; boostProcesses = $boost; edgeProcesses = @(Get-EdgeProcesses).Count }
}

function Get-ProfileProcesses {
    return @(Get-EdgeProcesses | Where-Object { Test-UsesProfile -CommandLine ([string]$_.CommandLine) -Dir $ProfileDir })
}

function Get-MediaStationProcess {
    return @(Get-Process -Name 'MediaStation' -ErrorAction SilentlyContinue) | Select-Object -First 1
}

function Resolve-MediaStationExe {
    if ($MediaStation.Length -gt 0) { return $MediaStation }
    $relative = 'src\MediaStation.App\bin\Release\net10.0-windows\win-x64\publish\MediaStation.exe'
    $repo = Split-Path -Parent $PSScriptRoot
    $candidates = @((Join-Path $repo $relative))
    try {
        $common = (& git -C $repo rev-parse --path-format=absolute --git-common-dir 2>$null)
        if ($LASTEXITCODE -eq 0 -and $common) { $candidates += (Join-Path (Split-Path -Parent ([string]$common).Trim()) $relative) }
    }
    catch { }
    foreach ($c in $candidates) { if (Test-Path -LiteralPath $c) { return $c } }
    return $candidates[0]
}

function Resolve-EdgeExe {
    foreach ($root in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $env:LOCALAPPDATA)) {
        if ([string]::IsNullOrWhiteSpace($root)) { continue }
        $candidate = Join-Path $root 'Microsoft\Edge\Application\msedge.exe'
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return $null
}

function Get-PageAssets {
    # What the host reads at each start (BrowserHost.LoadPageAssets): page\runtime.js and page\drivers\netflix\manifest.json
    # next to MediaStation.exe, the pointer policy of the netflix tile in apps.json (blocked by default, AD-8).
    param([string]$MediaStationExe)
    $assets = [ordered]@{ pageDir = $null; runtimePath = $null; runtime = $null; manifestPath = $null; startUrl = $script:DefaultStartUrl; driverVersion = $null; pointer = 'blocked'; problems = @() }
    $problems = New-Object System.Collections.Generic.List[string]
    $pageDir = Join-Path (Split-Path -Parent $MediaStationExe) 'page'
    $assets.pageDir = $pageDir
    $assets.runtimePath = Join-Path $pageDir 'runtime.js'
    if (Test-Path -LiteralPath $assets.runtimePath) { $assets.runtime = [System.IO.File]::ReadAllText($assets.runtimePath, [System.Text.Encoding]::UTF8) }
    else { $problems.Add("no $($assets.runtimePath)") }
    $manifestPath = Join-Path $pageDir 'drivers\netflix\manifest.json'
    if (-not (Test-Path -LiteralPath $manifestPath)) { $manifestPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'web\page\drivers\netflix\manifest.json' }
    $assets.manifestPath = $manifestPath
    try {
        $manifest = [System.IO.File]::ReadAllText($manifestPath) | ConvertFrom-Json
        if ($manifest.startUrl) { $assets.startUrl = [string]$manifest.startUrl }
        $assets.driverVersion = $manifest.driverVersion
    }
    catch { $problems.Add("manifest not read: $($_.Exception.Message); startUrl $($script:DefaultStartUrl)") }
    try {
        $apps = [System.IO.File]::ReadAllText((Join-Path $env:LOCALAPPDATA 'MediaStation\config\apps.json')) | ConvertFrom-Json
        $tile = @($apps.apps | Where-Object { $_.id -eq 'netflix' }) | Select-Object -First 1
        if ($null -ne $tile -and $tile.pointer) { $assets.pointer = [string]$tile.pointer }
    }
    catch { }
    $assets.problems = @($problems)
    return [pscustomobject]$assets
}

function Get-AgentStatusReason {
    param([hashtable]$Paths)
    $status = Read-JsonFile -Path $Paths.Status
    return (Test-AgentStatus -Status $status -Now ([DateTimeOffset]::UtcNow) -IsAlive { param($AgentPid) $null -ne (Get-Process -Id $AgentPid -ErrorAction SilentlyContinue) })
}

function Invoke-AgentCommand {
    # Writes cmd\<id>.cmd.json and waits for cmd\<id>.done.json from the agent; $null after the timeout.
    param([hashtable]$Paths, [string]$Action, [hashtable]$Data = @{}, [int]$TimeoutSeconds = 30)
    $id = '{0}-{1}' -f [DateTime]::UtcNow.ToString('yyyyMMddHHmmssfff', $script:Inv), ([Guid]::NewGuid().ToString('N').Substring(0, 6))
    $record = @{ id = $id; action = $Action; utc = [DateTimeOffset]::UtcNow.ToString('o') }
    foreach ($k in $Data.Keys) { $record[$k] = $Data[$k] }
    $tmp = Join-Path $Paths.Cmd "$id.tmp"
    [System.IO.File]::WriteAllText($tmp, ($record | ConvertTo-Json -Compress), $script:Utf8)
    [System.IO.File]::Move($tmp, (Join-Path $Paths.Cmd "$id.cmd.json"))
    $done = Join-Path $Paths.Cmd "$id.done.json"
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        if (Test-Path -LiteralPath $done) {
            $result = Read-JsonFile -Path $done
            if ($null -ne $result) { Remove-Item -LiteralPath $done -Force -ErrorAction SilentlyContinue; return $result }
        }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

# ---------------------------------------------------------------------------------------------------------------------
# CDP (Edge trials).
# ---------------------------------------------------------------------------------------------------------------------

function Get-CdpJson {
    param([string]$Path)
    $request = [System.Net.HttpWebRequest]::Create("http://127.0.0.1:$CdpPort$Path")
    $request.Proxy = $null
    $request.Timeout = 2000
    $response = $request.GetResponse()
    try { return ((New-Object System.IO.StreamReader($response.GetResponseStream())).ReadToEnd() | ConvertFrom-Json) } finally { $response.Dispose() }
}

function Invoke-Cdp {
    # One command on a CDP websocket; returns the reply's `result` (events before the reply are skipped).
    param([string]$WebSocketUrl, [string]$Method, [hashtable]$Params = @{}, [int]$TimeoutMs = 15000)
    $socket = New-Object System.Net.WebSockets.ClientWebSocket
    $socket.Options.Proxy = $null
    $cts = New-Object System.Threading.CancellationTokenSource $TimeoutMs
    try {
        [void]$socket.ConnectAsync([Uri]$WebSocketUrl, $cts.Token).GetAwaiter().GetResult()
        $request = @{ id = 1; method = $Method; params = $Params } | ConvertTo-Json -Compress -Depth 6
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($request)
        [void]$socket.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, $cts.Token).GetAwaiter().GetResult()
        $buffer = New-Object byte[] 65536
        while ($true) {
            $stream = New-Object System.IO.MemoryStream
            do {
                $received = $socket.ReceiveAsync([ArraySegment[byte]]::new($buffer), $cts.Token).GetAwaiter().GetResult()
                $stream.Write($buffer, 0, $received.Count)
            } while (-not $received.EndOfMessage)
            $text = [System.Text.Encoding]::UTF8.GetString($stream.ToArray())
            $reply = $text | ConvertFrom-Json
            if ($reply.id -eq 1) {
                if ($null -ne $reply.error) { throw ("$Method failed: " + ($reply.error | ConvertTo-Json -Compress)) }
                return $reply.result
            }
        }
    }
    finally { $socket.Abort(); $socket.Dispose(); $cts.Dispose() }
}

# ---------------------------------------------------------------------------------------------------------------------
# Agent (elevated, background).
# ---------------------------------------------------------------------------------------------------------------------

function Start-WprProcess {
    param([string[]]$Arguments)
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = Join-Path $env:SystemRoot 'System32\wpr.exe'
    $info.Arguments = Join-CommandLine $Arguments
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::Start($info)
    return @{ Process = $process; Out = $process.StandardOutput.ReadToEndAsync(); Err = $process.StandardError.ReadToEndAsync() }
}

function Complete-WprProcess {
    param([hashtable]$Handle, [int]$TimeoutMs)
    if (-not $Handle.Process.WaitForExit($TimeoutMs)) { return $null }
    $Handle.Process.WaitForExit()
    $text = (($Handle.Out.Result + ' ' + $Handle.Err.Result) -replace '\s+', ' ').Trim()
    return @{ exitCode = $Handle.Process.ExitCode; output = $text }
}

function Invoke-Wpr {
    param([string[]]$Arguments, [int]$TimeoutMs = 60000)
    try {
        $handle = Start-WprProcess -Arguments $Arguments
        $result = Complete-WprProcess -Handle $handle -TimeoutMs $TimeoutMs
        if ($null -eq $result) { try { $handle.Process.Kill() } catch { }; return @{ exitCode = -1; output = 'timeout' } }
        return $result
    }
    catch { return @{ exitCode = -1; output = $_.Exception.Message } }
}

function Invoke-AgentMode {
    $paths = Get-Paths -Base $Root
    foreach ($dir in @($paths.Root, $paths.Cmd, $paths.Wpr)) { [void](New-Item -ItemType Directory -Force -Path $dir) }
    $created = $false
    $mutex = New-Object System.Threading.Mutex($false, 'Local\MediaStationBug23Agent', [ref]$created)
    try { $owned = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $owned = $true }
    if (-not $owned) { exit 0 }

    $agentLog = $paths.AgentLog
    function Write-AgentLog { param([string]$Text) [System.IO.File]::AppendAllText($agentLog, ('{0} {1}' -f [DateTimeOffset]::UtcNow.ToString('o'), $Text) + "`r`n", $script:Utf8) }

    Initialize-Native
    $startedUtc = [DateTimeOffset]::UtcNow.ToString('o')
    $elevated = Test-Elevated
    $state = @{ wprRunning = $false; wprError = ''; ready = $false; lastRc = $null; save = $null }
    Write-AgentLog ("agent start pid $PID elevated $elevated root $($paths.Root)")
    [Bug23.KeyWatch]::Start($paths.Markers)

    # A WPR session left by an earlier agent would mix old data into the next trial.
    $cancel = Invoke-Wpr -Arguments @('-cancel') -TimeoutMs 30000
    Write-AgentLog ("wpr -cancel at start: {0} {1}" -f $cancel.exitCode, $cancel.output)
    if (Test-Path -LiteralPath $paths.Arm) {
        $start = Invoke-Wpr -Arguments @('-start', 'GPU', '-filemode')
        $state.wprRunning = ($start.exitCode -eq 0)
        if (-not $state.wprRunning) { $state.wprError = $start.output }
        Write-AgentLog ("armed cold trial: wpr -start GPU -filemode: {0} {1}" -f $start.exitCode, $start.output)
    }

    $writeStatus = {
        param([bool]$Stopped)
        Write-AtomicJson -Path $paths.Status -Record ([ordered]@{ pid = $PID; startedUtc = $startedUtc; heartbeatUtc = [DateTimeOffset]::UtcNow.ToString('o')
            ready = $state.ready; stopped = $Stopped; elevated = $elevated; wpr = @{ running = $state.wprRunning; lastError = $state.wprError }
            lastSampleRc = $state.lastRc; markers = [Bug23.KeyWatch]::Count })
    }

    $next = [DateTimeOffset]::UtcNow
    $stop = $false
    try {
        while (-not $stop) {
            $now = [DateTimeOffset]::UtcNow
            if ($now -ge $next) {
                $next = $now.AddSeconds(1)
                if ($next -lt [DateTimeOffset]::UtcNow) { $next = [DateTimeOffset]::UtcNow.AddSeconds(1) }
                try {
                    $rows = $null
                    $rc = [Bug23.Display]::Query([ref]$rows)
                    $sample = [ordered]@{ utc = $now.ToString('o'); rc = $rc; paths = @() }
                    $sample.paths = @($rows | ForEach-Object {
                        [ordered]@{ src = $_.SourceId; t = $_.TargetId; adapter = $_.Adapter; name = $_.Name; tech = $_.Tech; w = $_.SrcW; h = $_.SrcH
                            aw = $_.ActW; ah = $_.ActH; hz = [math]::Round($_.Refresh, 3); vhz = [math]::Round($_.VSync, 3); avail = $_.Available
                            hdrS = $_.HdrSupported; hdrE = $_.HdrEnabled; bpc = $_.Bpc; enc = $_.Encoding; colorRc = $_.ColorRc } })
                    try {
                        $sample.wmi = @(Get-CimInstance -Namespace 'root\wmi' -ClassName WmiMonitorBasicDisplayParams -ErrorAction Stop |
                            ForEach-Object { [ordered]@{ inst = $_.InstanceName; active = $_.Active } })
                    }
                    catch { $sample.wmi = @(); $sample.wmiError = $_.Exception.Message }
                    $state.lastRc = $rc
                    Add-Jsonl -Record $sample -Path (Get-SamplesPath -Base $paths.Root -Utc $now)
                    $state.ready = $true
                }
                catch { Write-AgentLog ("sample failed: " + $_.Exception.Message) }
                try { & $writeStatus $false } catch { }
            }

            $key = $null
            while ([Bug23.KeyWatch]::Pending.TryDequeue([ref]$key)) {
                if ($state.wprRunning) { [void](Invoke-Wpr -Arguments @('-marker', "bug23-$key") -TimeoutMs 10000) }
                Write-AgentLog "marker $key"
            }

            if ($null -ne $state.save) {
                $result = Complete-WprProcess -Handle $state.save.handle -TimeoutMs 0
                if ($null -ne $result) {
                    $size = $null
                    if (Test-Path -LiteralPath $state.save.path) { $size = (Get-Item -LiteralPath $state.save.path).Length }
                    $state.wprRunning = $false
                    Write-AtomicJson -Path (Join-Path $paths.Cmd ($state.save.id + '.done.json')) -Record @{ id = $state.save.id; ok = ($result.exitCode -eq 0); exitCode = $result.exitCode; output = $result.output; path = $state.save.path; sizeBytes = $size }
                    Write-AgentLog ("wpr -stop {0}: {1} {2}" -f $state.save.path, $result.exitCode, $result.output)
                    $state.save = $null
                }
            }

            foreach ($file in @(Get-ChildItem -LiteralPath $paths.Cmd -Filter '*.cmd.json' -ErrorAction SilentlyContinue | Sort-Object Name)) {
                $command = Read-JsonFile -Path $file.FullName
                Remove-Item -LiteralPath $file.FullName -Force -ErrorAction SilentlyContinue
                if ($null -eq $command) { continue }
                # The id names the answer file: only the form Invoke-AgentCommand writes, so no path leaves cmd\.
                if ([string]$command.id -notmatch '^[0-9]{17}-[0-9a-f]{6}$') { Write-AgentLog ("command refused, bad id: {0}" -f $file.Name); continue }
                $donePath = Join-Path $paths.Cmd ($command.id + '.done.json')
                Write-AgentLog ("command {0} {1}" -f $command.action, $command.id)
                switch ([string]$command.action) {
                    'wpr-start' {
                        if ($state.wprRunning) { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $true; output = 'already recording' } }
                        else {
                            $r = Invoke-Wpr -Arguments @('-start', 'GPU', '-filemode')
                            $state.wprRunning = ($r.exitCode -eq 0)
                            $state.wprError = if ($state.wprRunning) { '' } else { $r.output }
                            Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $state.wprRunning; exitCode = $r.exitCode; output = $r.output }
                        }
                    }
                    'wpr-save' {
                        if (-not (Test-WprSavePath -Path ([string]$command.path) -WprDir $paths.Wpr)) { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $false; output = "refused: the path must be an .etl file in $($paths.Wpr)" } }
                        elseif ($null -ne $state.save) { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $false; output = 'a save is running' } }
                        elseif (-not $state.wprRunning) { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $false; output = 'WPR is not recording' } }
                        else {
                            try { $state.save = @{ id = $command.id; path = [string]$command.path; handle = (Start-WprProcess -Arguments @('-stop', [string]$command.path)) } }
                            catch { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $false; output = $_.Exception.Message } }
                        }
                    }
                    'wpr-cancel' {
                        if ($null -ne $state.save) { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $false; output = 'a save is running' } }
                        else {
                            $r = Invoke-Wpr -Arguments @('-cancel') -TimeoutMs 60000
                            $state.wprRunning = $false
                            Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = ($r.exitCode -eq 0); exitCode = $r.exitCode; output = $r.output }
                        }
                    }
                    'ping' { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $true; output = 'pong' } }
                    'stop' { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $true; output = 'stopping' }; $stop = $true }
                    default { Write-AtomicJson -Path $donePath -Record @{ id = $command.id; ok = $false; output = 'unknown action' } }
                }
            }
            Start-Sleep -Milliseconds 200
        }
    }
    finally {
        [Bug23.KeyWatch]::Stop()
        if ($state.wprRunning -and $null -eq $state.save) { [void](Invoke-Wpr -Arguments @('-cancel') -TimeoutMs 30000) }
        $state.ready = $false
        try { & $writeStatus $true } catch { }
        Write-AgentLog 'agent stop'
        $mutex.ReleaseMutex()
    }
    exit 0
}

# ---------------------------------------------------------------------------------------------------------------------
# Trials (unelevated, in the calling shell or in the Cold task).
# ---------------------------------------------------------------------------------------------------------------------

function Stop-NotStarted {
    param([hashtable]$Paths, [int]$TrialNumber, [string]$TrialKind, [string]$Reason)
    try { Add-Jsonl -Path $Paths.Trials -Record ([ordered]@{ event = 'notStarted'; number = $TrialNumber; kind = $TrialKind; utc = [DateTimeOffset]::UtcNow.ToString('o'); reason = $Reason }) } catch { }
    Write-Host "TRIAL $TrialNumber could not start: $Reason" -ForegroundColor Yellow
    exit 2
}

function Add-TrialStep {
    # One `step` record of the trial in trials.jsonl (the summary and -Report list them) and a note.
    param([hashtable]$Paths, [int]$TrialNumber, [string]$Step, [string]$Detail, [hashtable]$Data = @{})
    $record = [ordered]@{ event = 'step'; number = $TrialNumber; utc = [DateTimeOffset]::UtcNow.ToString('o'); step = $Step; detail = $Detail }
    foreach ($k in $Data.Keys) { $record[$k] = $Data[$k] }
    Add-Jsonl -Path $Paths.Trials -Record $record
    Note ("trial {0}: {1}: {2}" -f $TrialNumber, $Step, $Detail)
}

function Get-MachineState {
    # The input of Test-TrialPreconditions.
    param([string]$MediaStationExe, [object]$Assets, [string[]]$Extra)
    Initialize-Native
    $ms = Get-MediaStationProcess
    $foregroundPid = 0
    try { $foregroundPid = [Bug23.Win]::ForegroundPid() } catch { }
    return @{
        msRunning = ($null -ne $ms)
        msForeground = ($null -ne $ms -and $foregroundPid -eq $ms.Id)
        profileBusy = (@(Get-ProfileProcesses).Count -gt 0)
        portBusy = (@(Get-NetTCPConnection -LocalPort $CdpPort -State Listen -ErrorAction SilentlyContinue).Count -gt 0)
        edgeExe = ($null -ne (Resolve-EdgeExe))
        msExe = ($MediaStationExe.Length -gt 0 -and (Test-Path -LiteralPath $MediaStationExe))
        runtime = ($null -ne $Assets -and -not [string]::IsNullOrWhiteSpace([string]$Assets.runtime))
        extra = @(Split-ExtraArgs $Extra).Count
    }
}

function Start-MediaStation {
    # As check-smoke: Process.Start of the Release publish, in its folder.
    param([string]$Exe)
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = $Exe
    $info.UseShellExecute = $false
    $info.WorkingDirectory = Split-Path -Parent $Exe
    return [System.Diagnostics.Process]::Start($info)
}

function Start-TrialEdge {
    # As ProcessBrowserLauncher: no shell, and without an inherited __COMPAT_LAYER (with it Edge restarts itself and the
    # started root exits at once, story 6.4).
    param([object]$Edge)
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = [string]$Edge.exe
    $info.Arguments = Join-CommandLine $Edge.args
    $info.UseShellExecute = $false
    if ($info.EnvironmentVariables.ContainsKey('__COMPAT_LAYER')) { $info.EnvironmentVariables.Remove('__COMPAT_LAYER') }
    return [System.Diagnostics.Process]::Start($info)
}

function Wait-EdgeWindow {
    # The browser window of the Edge tree (WindowTreePicker.Pick); 0 after the timeout. Looks only, changes nothing.
    param([int]$RootPid, [int]$Seconds = $script:EdgeWindowSeconds)
    $found = @{ hwnd = [long]0 }
    [void](Wait-For -Seconds $Seconds -Condition { $found.hwnd = [Bug23.Win]::FindBrowserWindow($RootPid); $found.hwnd -ne 0 })
    return $found.hwnd
}

function Wait-CdpPage {
    # The first `page` target of /json/list (CdpTargets), $null after the timeout.
    param([int]$Seconds = $script:CdpSeconds)
    $found = @{ page = $null }
    [void](Wait-For -Seconds $Seconds -Condition { try { $found.page = @(Get-CdpJson -Path '/json/list' | Where-Object { $_.type -eq 'page' -and $_.webSocketDebuggerUrl }) | Select-Object -First 1; $null -ne $found.page } catch { $false } })
    return $found.page
}

function Close-TrialEdge {
    # After a trial of b, c or d: SystemInfo.getInfo to trial-<n>-gpu.json (with -Gpu), Browser.close, then the profile's
    # trees are killed if any is left after 10 s. Returns the GPU file or $null.
    param([hashtable]$Paths, [int]$TrialNumber, [System.Collections.Generic.List[string]]$Problems, [switch]$Gpu)
    $gpuPath = $null
    try {
        $browser = Get-CdpJson -Path '/json/version'
        if ($Gpu) {
            try {
                $info = Invoke-Cdp -WebSocketUrl $browser.webSocketDebuggerUrl -Method 'SystemInfo.getInfo'
                $gpuPath = Join-Path $Paths.Root ("trial-$TrialNumber-gpu.json")
                [System.IO.File]::WriteAllText($gpuPath, ($info | ConvertTo-Json -Depth 12), $script:Utf8)
            }
            catch { $Problems.Add("SystemInfo.getInfo failed: $($_.Exception.Message)"); $gpuPath = $null }
        }
        try { [void](Invoke-Cdp -WebSocketUrl $browser.webSocketDebuggerUrl -Method 'Browser.close' -TimeoutMs 5000) } catch { }
    }
    catch { $Problems.Add("CDP /json/version not reachable after the trial: $($_.Exception.Message)") }
    if (-not (Wait-For -Seconds 10 -Condition { @(Get-ProfileProcesses).Count -eq 0 })) { Stop-Profile -ProfileProcesses { Get-ProfileProcesses } }
    if (@(Get-ProfileProcesses).Count -gt 0) { $Problems.Add('Edge of the trial still runs after Browser.close and taskkill') }
    return $gpuPath
}

function Stop-FailedTrial {
    # Exit 2 after the start record: Edge closed (with -CloseEdge), WPR cancelled, a stop record with `failed`.
    param([hashtable]$Paths, [int]$TrialNumber, [string]$TrialKind, [string]$Reason, [object]$Wpr, [System.Collections.Generic.List[string]]$Problems, [switch]$CloseEdge)
    if ($CloseEdge) { [void](Close-TrialEdge -Paths $Paths -TrialNumber $TrialNumber -Problems $Problems) }
    if ($Wpr.ok) {
        $cancel = Invoke-AgentCommand -Paths $Paths -Action 'wpr-cancel' -TimeoutSeconds 90
        if ($null -eq $cancel -or -not $cancel.ok) { $Problems.Add('WPR cancel failed') }
        $script:TrialWprOpen = $false
    }
    Add-Jsonl -Path $Paths.Trials -Record ([ordered]@{ event = 'stop'; number = $TrialNumber; kind = $TrialKind; utc = [DateTimeOffset]::UtcNow.ToString('o'); failed = $Reason; files = [ordered]@{}; problems = @($Problems) })
    Write-Host "TRIAL $TrialNumber could not run: $Reason" -ForegroundColor Yellow
    exit 2
}

function Connect-HostCdp {
    # Variant d: the host methods of AD-1 on the page target (InstallAsync, ConfirmVersionAsync), then Page.reload so the
    # page script runs on the Netflix document the browser opened. The session stays open (Bug23.CdpHold).
    param([hashtable]$Paths, [int]$TrialNumber, [object]$Page, [string]$InitScript, [System.Collections.Generic.List[string]]$Problems)
    $hold = New-Object Bug23.CdpHold
    $hold.Connect([string]$Page.webSocketDebuggerUrl, (Join-Path $Paths.Root ("trial-$TrialNumber-cdp.jsonl")), $script:BindingName, 10000)
    $calls = @(
        @('Runtime.addBinding', (@{ name = $script:BindingName } | ConvertTo-Json -Compress)),
        @('Page.enable', '{}'),
        @('Page.addScriptToEvaluateOnNewDocument', (@{ source = $InitScript } | ConvertTo-Json -Compress)),
        @('Browser.getVersion', '{}'),
        @('Page.reload', '{}'))
    foreach ($call in $calls) {
        $reply = ''
        try { $reply = $hold.Send($call[0], $call[1], 15000) } catch { $reply = 'no reply: ' + $_.Exception.GetBaseException().Message }
        $ok = $reply -match '^\{"id":\d+,"result"'
        if (-not $ok) { $Problems.Add(('{0}: {1}' -f $call[0], $reply)) }
        $detail = if ($reply.Length -gt 200) { $reply.Substring(0, 200) + '...' } else { $reply }
        Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step ('cdp ' + $call[0]) -Detail ('ok {0}: {1}' -f $ok, $detail)
    }
    return $hold
}

function Invoke-TrialRun {
    # The WPR session of the trial (in a cold trial the agent started it from the arm file) is cancelled on any exit
    # that did not save it: a refused start, a failed step, an error or Ctrl+C.
    param([hashtable]$Paths, [int]$TrialNumber, [string]$Variant, [string]$Start, [string]$TrialKind, [int]$TrialSeconds,
        [string]$MediaStationExe = '', [string[]]$Extra = @())
    $script:TrialWprOpen = ($Start -eq 'cold')
    try { Invoke-TrialSteps @PSBoundParameters }
    finally {
        if ($script:TrialWprOpen) { try { [void](Invoke-AgentCommand -Paths $Paths -Action 'wpr-cancel' -TimeoutSeconds 20) } catch { } }
    }
}

function Invoke-TrialSteps {
    param([hashtable]$Paths, [int]$TrialNumber, [string]$Variant, [string]$Start, [string]$TrialKind, [int]$TrialSeconds,
        [string]$MediaStationExe = '', [string[]]$Extra = @())
    if ($TrialNumber -le 0) { Write-Host 'TRIAL could not start: -Number n (1 or more) is required' -ForegroundColor Yellow; exit 2 }
    $existing = @((Read-Jsonl -Path $Paths.Trials) | Where-Object { $_.event -eq 'start' -and [int]$_.number -eq $TrialNumber })
    if ($existing.Count -gt 0) { Write-Host "TRIAL $TrialNumber could not start: trials.jsonl already has trial $TrialNumber" -ForegroundColor Yellow; exit 2 }

    $reason = Get-AgentStatusReason -Paths $Paths
    if ($reason) { Stop-NotStarted -Paths $Paths -TrialNumber $TrialNumber -TrialKind $TrialKind -Reason "monitoring does not work: $reason" }
    if ($MediaStationExe.Length -eq 0) { $MediaStationExe = Resolve-MediaStationExe }
    $assets = Get-PageAssets -MediaStationExe $MediaStationExe
    if ($StartUrl.Length -gt 0) { $assets.startUrl = $StartUrl }
    $state = Get-MachineState -MediaStationExe $MediaStationExe -Assets $assets -Extra $Extra
    $reason = Test-TrialPreconditions -Variant $Variant -Start $Start -State $state
    if ($reason) { Stop-NotStarted -Paths $Paths -TrialNumber $TrialNumber -TrialKind $TrialKind -Reason $reason }
    $reason = Wait-ForegroundLock -LockWaitMinutes $LockWaitMinutes
    if ($reason) { Stop-NotStarted -Paths $Paths -TrialNumber $TrialNumber -TrialKind $TrialKind -Reason $reason }

    $problems = New-Object System.Collections.Generic.List[string]
    $wpr = Invoke-AgentCommand -Paths $Paths -Action 'wpr-start' -TimeoutSeconds 60
    if ($null -eq $wpr) { $wpr = [pscustomobject]@{ ok = $false; output = 'no answer from the agent in 60 s' } }
    if (-not $wpr.ok) { $problems.Add("WPR did not start: $($wpr.output)") }
    else { $script:TrialWprOpen = $true }
    $agentStatus = Read-JsonFile -Path $Paths.Status

    $withEdge = @('b', 'c', 'd') -contains $Variant
    $record = [ordered]@{ event = 'start'; number = $TrialNumber; kind = $TrialKind; variant = $Variant; start = $Start; utc = $null
        computer = $env:COMPUTERNAME; seconds = $TrialSeconds; boot = (Get-BootInfo); startupBoost = (Get-StartupBoostState); mediaStation = $null
        wpr = @{ ok = [bool]$wpr.ok; output = [string]$wpr.output }; agent = @{ pid = $agentStatus.pid; startedUtc = $agentStatus.startedUtc }; edge = $null; page = $null }
    $edgeLog = Join-Path $Paths.Root ("trial-$TrialNumber-edge.log")
    if ($withEdge) {
        $edgeArgs = Get-EdgeArguments -UserDataDir $ProfileDir -Port $CdpPort -LogFile $edgeLog -Extra $Extra -Url $assets.startUrl
        $exe = Resolve-EdgeExe
        $record.edge = [ordered]@{ exe = $exe; args = $edgeArgs; commandLine = ('"{0}" {1}' -f $exe, (Join-CommandLine $edgeArgs)); extra = @(Split-ExtraArgs $Extra); startUrl = $assets.startUrl }
    }
    $initScript = $null
    if ($Variant -eq 'd') {
        $initScript = New-InitScript -RuntimeSource $assets.runtime -Service 'netflix' -DriverVersion $assets.driverVersion -Pointer $assets.pointer
        $record.page = [ordered]@{ runtime = $assets.runtimePath; runtimeChars = ([string]$assets.runtime).Length; manifest = $assets.manifestPath; driverVersion = $assets.driverVersion; pointer = $assets.pointer; initScriptChars = $initScript.Length }
    }
    foreach ($p in @($assets.problems)) { if ($withEdge -and $p -and ($Variant -eq 'd' -or $p -like 'manifest*')) { $problems.Add("page assets: $p") } }

    $msProcess = Get-MediaStationProcess
    $record.utc = [DateTimeOffset]::UtcNow.ToString('o')
    if ($Start -eq 'cold' -and @('a', 'c') -contains $Variant) {
        $msProcess = Start-MediaStation -Exe $MediaStationExe
        $record.mediaStation = @{ pid = $msProcess.Id; path = $MediaStationExe; startedByTrial = $true }
    }
    elseif ($null -ne $msProcess) { $record.mediaStation = @{ pid = $msProcess.Id; path = $(try { $msProcess.Path } catch { $null }); startedByTrial = $false } }
    Add-Jsonl -Path $Paths.Trials -Record $record
    if ($record.mediaStation -and $record.mediaStation.startedByTrial) { Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step 'mediaStationStarted' -Detail ("pid {0}" -f $msProcess.Id) }

    if ($Variant -eq 'c' -and $Start -eq 'cold') {
        $msPid = $msProcess.Id
        if (-not (Wait-For -Seconds $script:ShellSeconds -Condition { [Bug23.Win]::ForegroundPid() -eq $msPid })) {
            Stop-FailedTrial -Paths $Paths -TrialNumber $TrialNumber -TrialKind $TrialKind -Wpr $wpr -Problems $problems -Reason ("the MediaStation shell is not in the foreground {0} s after its start (foreground {1})" -f $script:ShellSeconds, [Bug23.Win]::Foreground())
        }
        Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step 'shellForeground' -Detail ([Bug23.Win]::Foreground())
    }

    $hold = $null
    if ($withEdge) {
        $edgeProcess = Start-TrialEdge -Edge $record.edge
        Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step 'edgeStarted' -Detail ("pid {0}: {1}" -f $edgeProcess.Id, $record.edge.commandLine) -Data @{ edgePid = $edgeProcess.Id }
        $hwnd = Wait-EdgeWindow -RootPid $edgeProcess.Id
        if ($hwnd -eq 0) {
            if ($Variant -eq 'c') { Stop-FailedTrial -Paths $Paths -TrialNumber $TrialNumber -TrialKind $TrialKind -Wpr $wpr -Problems $problems -CloseEdge -Reason ("no Edge window in {0} s" -f $script:EdgeWindowSeconds) }
            $problems.Add(("no Edge window in {0} s" -f $script:EdgeWindowSeconds))
        }
        else {
            Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step 'edgeWindow' -Detail ("hwnd {0} class {1}; foreground {2}" -f $hwnd, [Bug23.Win]::ClassOf($hwnd), [Bug23.Win]::Foreground()) -Data @{ hwnd = $hwnd }
        }
        if ($Variant -eq 'c') {
            $activation = [Bug23.Win]::Activate($hwnd, $script:InjectionMarker)
            Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step 'activate' -Detail ("{0}; foreground {1}" -f $activation, [Bug23.Win]::Foreground())
            if ($activation -notlike '*result=completed') { $problems.Add("activation: $activation") }
        }
        if ($Variant -eq 'd') {
            $page = Wait-CdpPage
            if ($null -eq $page) { Stop-FailedTrial -Paths $Paths -TrialNumber $TrialNumber -TrialKind $TrialKind -Wpr $wpr -Problems $problems -CloseEdge -Reason ("no CDP page target on port {0} in {1} s" -f $CdpPort, $script:CdpSeconds) }
            try { $hold = Connect-HostCdp -Paths $Paths -TrialNumber $TrialNumber -Page $page -InitScript $initScript -Problems $problems }
            catch { Stop-FailedTrial -Paths $Paths -TrialNumber $TrialNumber -TrialKind $TrialKind -Wpr $wpr -Problems $problems -CloseEdge -Reason ("CDP connect failed: {0}" -f $_.Exception.GetBaseException().Message) }
        }
        Start-Sleep -Seconds 2
        Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step 'foregroundAfter2s' -Detail ([Bug23.Win]::Foreground())
    }

    # The user's -Seconds count from here, after the setup (a cold c waits for the shell, b to d for the Edge window).
    $begin = ConvertTo-UtcTime $record.utc
    $end = [DateTimeOffset]::UtcNow.AddSeconds($TrialSeconds)
    $what = switch ($Variant) {
        'a' { if ($Start -eq 'wake') { 'put UM760 to sleep (power button or Start > Sleep), wake it with the remote or the keyboard after a dozen seconds' } else { 'start Netflix from its tile, pick the profile and play' } }
        default { 'pick the profile and play' } }
    Note ("TRIAL {0} ({1}) runs until {2} local: {3}; Scroll Lock = picture gone, Pause = picture back" -f $TrialNumber, $TrialKind, $end.ToLocalTime().ToString('HH:mm:ss', $script:Inv), $what)
    while ([DateTimeOffset]::UtcNow -lt $end) { Start-Sleep -Milliseconds 500 }
    $stopUtc = [DateTimeOffset]::UtcNow

    $files = [ordered]@{}
    if ($null -ne $hold) {
        Add-TrialStep -Paths $Paths -TrialNumber $TrialNumber -Step 'cdpHeld' -Detail ("events {0}, binding refreshes {1}, closed '{2}'" -f $hold.Events, $hold.Rebinds, $hold.Closed)
        $hold.Close()
        $cdpLog = Join-Path $Paths.Root ("trial-$TrialNumber-cdp.jsonl")
        if (Test-Path -LiteralPath $cdpLog) { $files.cdp = $cdpLog }
    }
    if ($withEdge) {
        $gpu = Close-TrialEdge -Paths $Paths -TrialNumber $TrialNumber -Problems $problems -Gpu
        if ($gpu) { $files.gpu = $gpu }
        if (Test-Path -LiteralPath $edgeLog) { $files.edgeLog = $edgeLog }
    }

    $wprPath = Join-Path $Paths.Wpr ("trial-$TrialNumber.etl")
    if ($wpr.ok) {
        Note 'saving the WPR trace (can take a few minutes)'
        $saved = Invoke-AgentCommand -Paths $Paths -Action 'wpr-save' -Data @{ path = $wprPath } -TimeoutSeconds 900
        if ($null -eq $saved) { $problems.Add('WPR save: no answer from the agent in 900 s') }
        elseif (-not $saved.ok) { $problems.Add("WPR save failed: $($saved.output)") }
        else { $files.wpr = $wprPath; $script:TrialWprOpen = $false }
    }

    if ($null -ne $msProcess) {
        $runLines = @()
        try { $runLines = @(Get-RunEntries -ProcessId $msProcess.Id -LogsDir $LogsDir -ThroughOtherStarts -Raw) } catch { $problems.Add("MediaStation log: $($_.Exception.Message)") }
        $slice = @($runLines | Where-Object {
            $t = $null; if ($_ -match '"ts":"([^"]+)"') { $t = ConvertTo-UtcTime $Matches[1] }
            $null -ne $t -and $t -ge $begin.AddSeconds(-$script:WindowSeconds) -and $t -le $stopUtc.AddSeconds($script:WindowSeconds) })
        if ($slice.Count -eq 0) {
            # A MediaStation that was started before the newest log file: fall back to the time window of all files.
            $slice = @((Read-MediaStationLog -Dir $LogsDir -From $begin.AddSeconds(-$script:WindowSeconds) -To $stopUtc.AddSeconds($script:WindowSeconds)) | ForEach-Object { $_._line })
        }
        $slicePath = Join-Path $Paths.Root ("trial-$TrialNumber-mediastation.jsonl")
        [System.IO.File]::WriteAllLines($slicePath, [string[]]$slice, $script:Utf8)
        $files.mediastation = $slicePath
    }
    $events = Read-WindowsEvents -From $begin.AddSeconds(-$script:WindowSeconds) -To $stopUtc.AddSeconds($script:WindowSeconds)
    $eventsPath = Join-Path $Paths.Root ("trial-$TrialNumber-events.jsonl")
    [System.IO.File]::WriteAllLines($eventsPath, [string[]]@(@($events.events) | ForEach-Object { $_ | Select-Object utc, log, provider, id, level, message | ConvertTo-Json -Compress }), $script:Utf8)
    $files.events = $eventsPath
    $files.samples = @(Get-SamplesPath -Base $Paths.Root -Utc $begin; Get-SamplesPath -Base $Paths.Root -Utc $stopUtc) | Select-Object -Unique
    $files.markers = $Paths.Markers
    $summaryPath = Join-Path $Paths.Root ("trial-$TrialNumber-summary.txt")
    $files.summary = $summaryPath
    if (@($events.skipped).Count -gt 0) { $problems.Add(('event logs not readable: {0}' -f (@($events.skipped) -join ', '))) }

    Add-Jsonl -Path $Paths.Trials -Record ([ordered]@{ event = 'stop'; number = $TrialNumber; kind = $TrialKind; utc = $stopUtc.ToString('o'); files = $files; problems = @($problems) })
    $info = Get-Trial -TrialsPath $Paths.Trials -TrialNumber $TrialNumber
    $lines = Format-TrialReport -TrialInfo $info -Paths $Paths -MediaStationLogs $LogsDir
    [System.IO.File]::WriteAllLines($summaryPath, [string[]]$lines, $script:Utf8)
    foreach ($line in $lines) { Write-Host $line }
    exit 0
}

function Invoke-ColdRun {
    # The Cold task at each logon: nothing unless a cold trial is armed and the system restarted since.
    $paths = Get-Paths -Base $Root
    $arm = Read-JsonFile -Path $paths.Arm
    if ($null -eq $arm) { exit 0 }
    $variant = if ($arm.variant) { [string]$arm.variant } else { 'a' }
    $kind = if ($variant -eq 'a') { 'a-cold' } else { $variant }
    $boot = Get-BootInfo
    $armed = ConvertTo-UtcTime $arm.armedUtc
    $lastBoot = ConvertTo-UtcTime $boot.lastBootUtc
    if ($null -ne $lastBoot -and $null -ne $armed -and $lastBoot -lt $armed) {
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'notStarted'; number = [int]$arm.number; kind = $kind; utc = [DateTimeOffset]::UtcNow.ToString('o'); reason = 'logon without a restart since arming; still armed' })
        # The agent started WPR at its start because the arm file exists; no trial will save it.
        try { [void](Invoke-AgentCommand -Paths $paths -Action 'wpr-cancel' -TimeoutSeconds 20) } catch { }
        exit 0
    }
    # The arm file stays until the agent is ready: the agent starts WPR at its own start when it sees the file.
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($script:ReadySeconds)
    $reason = 'not checked'
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        $status = Read-JsonFile -Path $paths.Status
        $fresh = $null -ne $status -and $null -ne $lastBoot -and (ConvertTo-UtcTime $status.startedUtc) -ge $lastBoot
        $reason = if ($fresh) { Get-AgentStatusReason -Paths $paths } else { 'no agent started since the restart' }
        if (-not $reason) { break }
        Start-Sleep -Seconds 1
    }
    Move-Item -LiteralPath $paths.Arm -Destination ($paths.Arm + '.taken') -Force
    $what = if (@('a', 'c') -contains $variant) { 'MediaStation not started' } else { 'Edge not started' }
    if ($reason) {
        # Best effort: an agent that comes up late has WPR running from the arm file.
        try { [void](Invoke-AgentCommand -Paths $paths -Action 'wpr-cancel' -TimeoutSeconds 20) } catch { }
        Stop-NotStarted -Paths $paths -TrialNumber ([int]$arm.number) -TrialKind $kind -Reason ("no agent ready in {0} s: {1}; {2}" -f $script:ReadySeconds, $reason, $what)
    }
    Invoke-TrialRun -Paths $paths -TrialNumber ([int]$arm.number) -Variant $variant -Start 'cold' -TrialKind $kind -TrialSeconds ([int]$arm.seconds) -MediaStationExe ([string]$arm.mediaStation) -Extra @($arm.extra | Where-Object { $_ })
}

# ---------------------------------------------------------------------------------------------------------------------
# Install and uninstall (one UAC prompt each).
# ---------------------------------------------------------------------------------------------------------------------

function Start-ElevatedSelf {
    param([string[]]$Arguments)
    $list = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"{0}"' -f $PSCommandPath)) + $Arguments
    return Start-Process -FilePath 'powershell.exe' -Verb RunAs -WindowStyle Hidden -ArgumentList ($list -join ' ') -PassThru -Wait
}

function Invoke-Elevated {
    # Reruns this mode elevated and returns its result record (written to -ResultFile).
    param([string]$Mode)
    $result = Join-Path $env:TEMP ('bug23-{0}-{1}.json' -f $Mode, [Guid]::NewGuid().ToString('N'))
    try { [void](Start-ElevatedSelf -Arguments @("-$Mode", '-Root', ('"{0}"' -f $Root), '-ResultFile', ('"{0}"' -f $result))) }
    catch { Write-Host "the UAC prompt was declined: $($_.Exception.Message)" -ForegroundColor Yellow; exit 1 }
    $record = Read-JsonFile -Path $result
    Remove-Item -LiteralPath $result -Force -ErrorAction SilentlyContinue
    if ($null -eq $record) { Write-Host "the elevated -$Mode wrote no result" -ForegroundColor Yellow; exit 1 }
    return $record
}

function Write-Result {
    param([object]$Record)
    if ($ResultFile.Length -gt 0) { [System.IO.File]::WriteAllText($ResultFile, ($Record | ConvertTo-Json -Compress -Depth 6), $script:Utf8) }
}

function Invoke-InstallMode {
    $paths = Get-Paths -Base $Root
    if (-not (Test-Elevated)) {
        $record = Invoke-Elevated -Mode 'Install'
        if (-not $record.ok) { Write-Host "install failed: $($record.error)" -ForegroundColor Yellow; exit 1 }
        Note ("tasks registered: {0}" -f (@($record.tasks) -join ', '))
        $deadline = [DateTimeOffset]::UtcNow.AddSeconds($script:ReadySeconds)
        $reason = 'not checked'
        while ([DateTimeOffset]::UtcNow -lt $deadline) {
            $reason = Get-AgentStatusReason -Paths $paths
            if (-not $reason) { break }
            Start-Sleep -Seconds 1
        }
        if ($reason) { Write-Host "the agent is not ready after $($script:ReadySeconds) s: $reason" -ForegroundColor Yellow; exit 2 }
        $status = Read-JsonFile -Path $paths.Status
        Note ("agent ready: pid {0}, elevated {1}, sample rc {2}" -f $status.pid, $status.elevated, $status.lastSampleRc)
        exit 0
    }
    try {
        foreach ($dir in @($paths.Root, $paths.Cmd, $paths.Wpr)) { [void](New-Item -ItemType Directory -Force -Path $dir) }
        # Admin-only: no inherited ACL from ProgramData (Users may create files there); Administrators and SYSTEM full
        # control, Users read and execute. Owner Administrators: a folder a user created first would keep that user's
        # right to change its ACL.
        [void](New-Item -ItemType Directory -Force -Path $script:BinDir)
        & icacls.exe $script:InstallDir /setowner '*S-1-5-32-544' /T /Q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "icacls /setowner on $($script:InstallDir) failed with $LASTEXITCODE" }
        & icacls.exe $script:InstallDir /inheritance:r /grant:r '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-545:(OI)(CI)RX' /T /Q | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "icacls on $($script:InstallDir) failed with $LASTEXITCODE" }
        Copy-Item -LiteralPath $PSCommandPath -Destination (Join-Path $script:BinDir 'bug23-monitor.ps1') -Force
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'MediaStation.Checks.psm1') -Destination (Join-Path $script:BinDir 'MediaStation.Checks.psm1') -Force
        $script = Join-Path $script:BinDir 'bug23-monitor.ps1'
        $user = '{0}\{1}' -f $env:USERDOMAIN, $env:USERNAME
        $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -StartWhenAvailable
        $trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
        $common = '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "{0}" -Root "{1}"' -f $script, $paths.Root
        $agentAction = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "$common -Agent"
        $coldAction = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "$common -ColdRun"
        $high = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
        $limited = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
        [void](Register-ScheduledTask -TaskName $script:AgentTask -Action $agentAction -Trigger $trigger -Principal $high -Settings $settings -Force)
        [void](Register-ScheduledTask -TaskName $script:ColdTask -Action $coldAction -Trigger $trigger -Principal $limited -Settings $settings -Force)
        Start-ScheduledTask -TaskName $script:AgentTask
        Write-Result ([ordered]@{ ok = $true; tasks = @($script:AgentTask, $script:ColdTask); script = $script })
    }
    catch { Write-Result ([ordered]@{ ok = $false; error = $_.Exception.Message }) }
    exit 0
}

function Invoke-UninstallMode {
    $paths = Get-Paths -Base $Root
    if (-not (Test-Elevated)) {
        $record = Invoke-Elevated -Mode 'Uninstall'
        $left = @(Get-ScheduledTask -TaskName 'MediaStation-Bug23*' -ErrorAction SilentlyContinue | ForEach-Object { $_.TaskName })
        Note ("tasks left: {0}" -f $(if ($left.Count -gt 0) { $left -join ', ' } else { 'none' }))
        Note ("wpr -status: {0}" -f $record.wprStatus)
        if ([string]$record.wprStatus -notlike '*not recording*') { Write-Host "uninstall incomplete: WPR may still record ($($record.wprStatus))" -ForegroundColor Yellow; exit 1 }
        if ($left.Count -gt 0 -or -not $record.ok) { Write-Host "uninstall incomplete: $($record.error)" -ForegroundColor Yellow; exit 1 }
        exit 0
    }
    $errors = New-Object System.Collections.Generic.List[string]
    try {
        $status = Read-JsonFile -Path $paths.Status
        if ((Test-Path -LiteralPath $paths.Cmd) -and $null -ne $status -and -not $status.stopped) {
            [void](Invoke-AgentCommand -Paths $paths -Action 'stop' -TimeoutSeconds 15)
            [void](Wait-For -Seconds 15 -Condition { $null -eq (Get-Process -Id ([int]$status.pid) -ErrorAction SilentlyContinue) })
            Stop-Process -Id ([int]$status.pid) -Force -ErrorAction SilentlyContinue
        }
    }
    catch { $errors.Add("agent stop: $($_.Exception.Message)") }
    foreach ($name in @($script:AgentTask, $script:ColdTask)) {
        try { Stop-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue } catch { }
    }
    try { Get-ScheduledTask -TaskName 'MediaStation-Bug23*' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false } catch { $errors.Add("unregister: $($_.Exception.Message)") }
    $cancel = Invoke-Wpr -Arguments @('-cancel') -TimeoutMs 60000
    $wprStatus = Invoke-Wpr -Arguments @('-status') -TimeoutMs 30000
    if (Test-Path -LiteralPath $paths.Arm) { Remove-Item -LiteralPath $paths.Arm -Force -ErrorAction SilentlyContinue }
    try { if (Test-Path -LiteralPath $script:InstallDir) { Remove-Item -LiteralPath $script:InstallDir -Recurse -Force } } catch { $errors.Add("remove $($script:InstallDir): $($_.Exception.Message)") }
    Write-Result ([ordered]@{ ok = ($errors.Count -eq 0); error = ($errors -join '; '); wprCancel = $cancel.output; wprStatus = $wprStatus.output })
    exit 0
}

function Invoke-ArmColdMode {
    $paths = Get-Paths -Base $Root
    $resolved = Resolve-TrialKind -Mode 'ArmCold' -Value $Kind
    if ($resolved.error) { Write-Host $resolved.error -ForegroundColor Yellow; exit 2 }
    if ($Number -le 0) { Write-Host '-ArmCold needs -Number n' -ForegroundColor Yellow; exit 2 }
    if (@((Read-Jsonl -Path $paths.Trials) | Where-Object { $_.event -eq 'start' -and [int]$_.number -eq $Number }).Count -gt 0) { Write-Host "trials.jsonl already has trial $Number" -ForegroundColor Yellow; exit 2 }
    if ($null -eq (Get-ScheduledTask -TaskName $script:ColdTask -ErrorAction SilentlyContinue)) { Write-Host "no task $($script:ColdTask): run -Install" -ForegroundColor Yellow; exit 2 }
    $exe = Resolve-MediaStationExe
    $extra = @(Split-ExtraArgs $ExtraEdgeArgs)
    # The checks that do not depend on the state after the restart (MediaStation, profile, port are looked at then).
    $state = @{ msRunning = $false; msForeground = $true; profileBusy = $false; portBusy = $false; edgeExe = ($null -ne (Resolve-EdgeExe))
        msExe = (Test-Path -LiteralPath $exe); runtime = (-not [string]::IsNullOrWhiteSpace([string](Get-PageAssets -MediaStationExe $exe).runtime)); extra = $extra.Count }
    $reason = Test-TrialPreconditions -Variant $resolved.variant -Start 'cold' -State $state
    if ($reason) { Write-Host "cold trial $Number not armed: $reason" -ForegroundColor Yellow; exit 2 }
    [void](New-Item -ItemType Directory -Force -Path $paths.Cmd)
    Write-AtomicJson -Path $paths.Arm -Record ([ordered]@{ number = $Number; variant = $resolved.variant; seconds = $Seconds; mediaStation = $exe; extra = $extra; armedUtc = [DateTimeOffset]::UtcNow.ToString('o') })
    $first = if (@('a', 'c') -contains $resolved.variant) { 'MediaStation' } else { 'Edge alone' }
    Note ("cold trial {0} ({1}) armed ({2} s, then {3}; {4}): use Start > Power > Restart (not Shut down)" -f $Number, $resolved.kind, $Seconds, $first, $exe)
    exit 0
}

# ---------------------------------------------------------------------------------------------------------------------
# Self-test.
# ---------------------------------------------------------------------------------------------------------------------

function Invoke-SelfTest {
    $failures = New-Object System.Collections.Generic.List[string]
    $check = {
        param([string]$Name, [object]$Actual, [object]$Expected)
        if ([string]$Actual -ne [string]$Expected) { $failures.Add("${Name}: got '$Actual', expected '$Expected'") }
        else { Write-Host "ok  $Name" }
    }
    $t0 = [DateTimeOffset]::new(2026, 11, 7, 10, 0, 0, [TimeSpan]::Zero)
    $iso = { param([double]$Offset) $t0.AddSeconds($Offset).ToString('o') }

    # +-10 s window, both ends included.
    $items = @(-11, -10, 0, 10, 10.5) | ForEach-Object { [pscustomobject]@{ _utc = $t0.AddSeconds($_); n = $_ } }
    & $check 'window +-10 s' (((Select-AroundMarker -Items $items -At $t0) | ForEach-Object { $_.n }) -join ',') '-10,0,10'
    & $check 'window +-10 s keeps 3' (Select-AroundMarker -Items $items -At $t0).Count 3

    $dir = Join-Path $env:TEMP ('bug23-selftest-' + [Guid]::NewGuid().ToString('N'))
    $paths = Get-Paths -Base $dir
    $logs = Join-Path $dir 'logs'
    foreach ($d in @($dir, $paths.Cmd, $paths.Wpr, $logs)) { [void](New-Item -ItemType Directory -Force -Path $d) }
    try {
        # Markers: one broken line is skipped, times and keys are read.
        $markerLines = @(
            ('{{"utc":"{0}","key":"ScrollLock","meaning":"zanik","source":"GetAsyncKeyState"}}' -f (& $iso 42)),
            'not json',
            ('{{"utc":"{0}","key":"Pause","meaning":"powrot","source":"GetAsyncKeyState"}}' -f (& $iso 50)))
        [System.IO.File]::WriteAllText($paths.Markers, (($markerLines -join "`n") + "`n"), $script:Utf8)
        $markers = Read-Jsonl -Path $paths.Markers
        & $check 'markers parsed' $markers.Count 2
        & $check 'marker key' $markers[0].key 'ScrollLock'
        & $check 'marker time' (Format-Utc $markers[0]._utc) '10:00:42.000Z'
        & $check 'marker meaning' $markers[1].meaning 'powrot'

        # Samples: 4K60 twice, no path, 4K30, 4K60 back -> 3 mode changes; a WMI flag also counts.
        $path4k = { param([double]$Hz) [ordered]@{ src = 0; t = 256; name = 'DELL P2415Q'; tech = 10; w = 3840; h = 2160; aw = 3840; ah = 2160; hz = $Hz; vhz = $Hz; avail = $true; hdrS = $false; hdrE = $false; bpc = 8; enc = 0 } }
        $wmiOn = @([ordered]@{ inst = 'DISPLAY\DELA0D0\1'; active = $true })
        $sampleDefs = @(
            @(30, @(& $path4k 60), $wmiOn), @(41, @(& $path4k 60), $wmiOn), @(42, @(), @()), @(45, @(& $path4k 30), $wmiOn),
            @(49, @(& $path4k 60), $wmiOn), @(51, @(& $path4k 60), $wmiOn))
        $samplesPath = Get-SamplesPath -Base $dir -Utc $t0
        foreach ($def in $sampleDefs) { Add-Jsonl -Path $samplesPath -Record ([ordered]@{ utc = (& $iso $def[0]); rc = 0; paths = @($def[1]); wmi = @($def[2]) }) }
        [System.IO.File]::AppendAllText($samplesPath, "{broken`n", $script:Utf8)
        $samples = Read-Samples -Base $dir -From $t0 -To $t0.AddSeconds(100)
        & $check 'samples parsed' $samples.Count 6
        $changes = Find-ModeChanges -Samples $samples
        & $check 'mode changes' $changes.Count 3
        & $check 'first change time' (Format-Utc $changes[0]._utc) '10:00:42.000Z'
        & $check 'first change is no path' ($changes[0].after -like '*paths=0*') $true
        & $check 'second change is 30 Hz' ($changes[1].after -like '*30.00Hz*') $true
        & $check 'signature names DP' ((Get-SampleSignature $samples[0]) -like '*DELL P2415Q|dp|3840x2160|3840x2160|60.00Hz|avail=True*bpc=8*') $true
        & $check 'no change for equal samples' (Find-ModeChanges -Samples @($samples[0], $samples[1])).Count 0

        # Edge arguments: BuildArguments item by item; b, c, d put the startUrl in place of InitialUrl and --log-file and the
        # extras between the flags and the URL.
        $repo = Split-Path -Parent $PSScriptRoot
        $launchSource = Join-Path $repo 'src\MediaStation.App\Hosts\Browser\BrowserLaunch.cs'
        $build = Get-BuildArguments -UserDataDir 'C:\p\netflix' -Port 9224
        & $check 'BuildArguments copy' ($build -join ' ') '--user-data-dir=C:\p\netflix --remote-debugging-port=9224 --no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required --kiosk about:blank'
        $variantArgs = Get-EdgeArguments -UserDataDir 'C:\p\netflix' -Port 9224 -LogFile 'C:\b\trial-1-edge.log' -Extra @('--enable-logging --v=1') -Url 'https://www.netflix.com/browse'
        & $check 'variant args' ($variantArgs -join ' ') '--user-data-dir=C:\p\netflix --remote-debugging-port=9224 --no-first-run --no-default-browser-check --autoplay-policy=no-user-gesture-required --kiosk --log-file=C:\b\trial-1-edge.log --enable-logging --v=1 https://www.netflix.com/browse'
        & $check 'variant args without log, extras and URL are BuildArguments' ((Get-EdgeArguments -UserDataDir 'C:\p\netflix' -Port 9224) -join ' ') ($build -join ' ')
        & $check 'variant args keep --kiosk' ($variantArgs -contains '--kiosk') $true
        & $check 'extra args split on white space' ((Split-ExtraArgs @('--enable-logging  --v=1', '--x')) -join '|') '--enable-logging|--v=1|--x'
        & $check 'no extra args count 0' @(Split-ExtraArgs @()).Count 0
        & $check 'one extra arg count 1' @(Split-ExtraArgs @('--v=1')).Count 1
        & $check 'extra args stay flat in JSON' (@{ extra = @(Split-ExtraArgs @('--a --b')) } | ConvertTo-Json -Compress) '{"extra":["--a","--b"]}'
        & $check 'command line quotes spaces' (Join-CommandLine @('--a=b c', '--d')) '"--a=b c" --d'
        $product = Get-ProductEdgeArguments -SourcePath $launchSource -UserDataDir 'C:\p\netflix' -Port 9224
        if ($null -eq $product) { Write-Host 'skip product arguments: BrowserLaunch.cs not found next to this script' }
        else { & $check 'arguments equal BrowserLaunch.BuildArguments' ($build -join ' ') ($product -join ' ') }

        # Page script: the golden strings of BrowserHostTests.Launch.cs and the shape of BuildInitScript in the source.
        & $check 'init script golden' (New-InitScript -RuntimeSource "// banner`n(() => { go(__msPageConfig); })();`n" -Service 'netflix' -DriverVersion '0.0.0' -Pointer 'blocked') ("(function (__msPageConfig) {`n// banner`n(() => { go(__msPageConfig); })();`n`n})(" + '{"binding":"__msBridge","deliverEvent":"__msDeliver","service":"netflix","driverVersion":"0.0.0","pointer":"blocked"});')
        & $check 'init script null version' (New-InitScript -RuntimeSource '(() => {})();' -Service 'netflix' -DriverVersion $null -Pointer 'blocked').EndsWith("`n})(" + '{"binding":"__msBridge","deliverEvent":"__msDeliver","service":"netflix","driverVersion":null,"pointer":"blocked"});') $true
        & $check 'init script keeps a trailing comment safe' (New-InitScript -RuntimeSource 'x(); // tail' -Service 'netflix' -DriverVersion '1' -Pointer 'allowed') ("(function (__msPageConfig) {`nx(); // tail`n})(" + '{"binding":"__msBridge","deliverEvent":"__msDeliver","service":"netflix","driverVersion":"1","pointer":"allowed"});')
        $shape = Get-ProductInitScriptShape -LaunchPath $launchSource -MessagesPath (Join-Path $repo 'src\MediaStation.Core\Contracts\PageMessages.cs')
        if ($null -eq $shape) { Write-Host 'skip product init script: sources not found next to this script' }
        else {
            & $check 'BuildInitScript template' $shape.template '$"(function ({PageConfigParameter}) {{\n{runtimeSource}\n}})({config});"'
            & $check 'BuildInitScript config keys' $shape.keys 'binding,deliverEvent,service,driverVersion,pointer'
            & $check 'BuildInitScript pointer values' $shape.pointerAllowed $true
            & $check 'PageConfigParameter' $shape.pageConfigParameter $script:PageConfigParameter
            & $check 'BindingName' $shape.bindingName $script:BindingName
            & $check 'DeliverEventName' $shape.deliverEventName $script:DeliverEventName
        }

        # Kinds and preconditions of the variants.
        & $check 'kind a-warm' ((Resolve-TrialKind -Mode 'Trial' -Value 'a-warm') | ForEach-Object { "$($_.variant)/$($_.start)/$($_.kind)" }) 'a/warm/a-warm'
        & $check 'kind d' ((Resolve-TrialKind -Mode 'Trial' -Value 'd') | ForEach-Object { "$($_.variant)/$($_.start)/$($_.kind)" }) 'd/warm/d'
        & $check 'trial a-cold refused' ((Resolve-TrialKind -Mode 'Trial' -Value 'a-cold').error -like '*-ArmCold -Kind a*') $true
        & $check 'trial without kind refused' ([bool](Resolve-TrialKind -Mode 'Trial' -Value '').error) $true
        & $check 'arm a' ((Resolve-TrialKind -Mode 'ArmCold' -Value 'a') | ForEach-Object { "$($_.variant)/$($_.start)/$($_.kind)" }) 'a/cold/a-cold'
        & $check 'arm c' ((Resolve-TrialKind -Mode 'ArmCold' -Value 'c') | ForEach-Object { "$($_.variant)/$($_.start)/$($_.kind)" }) 'c/cold/c'
        & $check 'arm a-warm refused' ([bool](Resolve-TrialKind -Mode 'ArmCold' -Value 'a-warm').error) $true
        $ready = { param([hashtable]$Over) $s = @{ msRunning = $false; msForeground = $false; profileBusy = $false; portBusy = $false; edgeExe = $true; msExe = $true; runtime = $true; extra = 0 }; foreach ($k in $Over.Keys) { $s[$k] = $Over[$k] }; $s }
        & $check 'b ready' (Test-TrialPreconditions -Variant 'b' -Start 'warm' -State (& $ready @{})) ''
        & $check 'b with MediaStation' ((Test-TrialPreconditions -Variant 'b' -Start 'warm' -State (& $ready @{ msRunning = $true })) -like 'MediaStation runs*') $true
        & $check 'b with busy profile' ((Test-TrialPreconditions -Variant 'b' -Start 'cold' -State (& $ready @{ profileBusy = $true })) -like 'profile in use*') $true
        & $check 'd without runtime.js' ((Test-TrialPreconditions -Variant 'd' -Start 'warm' -State (& $ready @{ runtime = $false })) -like '*runtime.js*') $true
        & $check 'c needs MediaStation' ((Test-TrialPreconditions -Variant 'c' -Start 'warm' -State (& $ready @{})) -like 'MediaStation is not running*') $true
        & $check 'c needs the shell in front' ((Test-TrialPreconditions -Variant 'c' -Start 'warm' -State (& $ready @{ msRunning = $true })) -like '*shell is not in the foreground*') $true
        & $check 'c ready' (Test-TrialPreconditions -Variant 'c' -Start 'warm' -State (& $ready @{ msRunning = $true; msForeground = $true })) ''
        & $check 'c cold ready' (Test-TrialPreconditions -Variant 'c' -Start 'cold' -State (& $ready @{})) ''
        & $check 'a-warm needs Netflix closed' ((Test-TrialPreconditions -Variant 'a' -Start 'warm' -State (& $ready @{ msRunning = $true; profileBusy = $true })) -like '*Netflix closed*') $true
        & $check 'a-wake ready' (Test-TrialPreconditions -Variant 'a' -Start 'wake' -State (& $ready @{ msRunning = $true; profileBusy = $true })) ''
        & $check 'a cold with MediaStation running' ((Test-TrialPreconditions -Variant 'a' -Start 'cold' -State (& $ready @{ msRunning = $true })) -like 'MediaStation already runs*') $true
        & $check 'a refuses extra Edge args' ((Test-TrialPreconditions -Variant 'a' -Start 'warm' -State (& $ready @{ msRunning = $true; extra = 1 })) -like '-ExtraEdgeArgs only*') $true

        # CDP messages of the held session (d): reply ids, event names, main frame navigations.
        Initialize-Native
        & $check 'cdp reply id' ([Bug23.CdpHold]::ReplyId('{"id":12,"result":{}}')) 12
        & $check 'cdp event is no reply' ([Bug23.CdpHold]::ReplyId('{"method":"Page.loadEventFired","params":{"id":3}}')) -1
        & $check 'cdp event method' ([Bug23.CdpHold]::EventMethod('{"method":"Runtime.bindingCalled","params":{}}')) 'Runtime.bindingCalled'
        & $check 'cdp main frame' ([Bug23.CdpHold]::IsMainFrameNavigated('{"method":"Page.frameNavigated","params":{"frame":{"id":"A","loaderId":"L","url":"https://www.netflix.com/browse"},"type":"Navigation"}}')) $true
        & $check 'cdp iframe' ([Bug23.CdpHold]::IsMainFrameNavigated('{"method":"Page.frameNavigated","params":{"frame":{"id":"B","parentId":"A","url":"about:blank"}}}')) $false
        & $check 'cdp escape' ([Bug23.CdpHold]::Escape("a`"b\c`n")) 'a\"b\\c '

        # Edge log: local time prefix to UTC, continuation lines keep the time of the line before.
        $localTime = New-Object DateTime(2026, 11, 7, 11, 0, 43, 123, ([DateTimeKind]::Local))
        $edgeLine = '[1234:5678:1107/110043.123456:ERROR:gpu_init.cc(441)] Passthrough is not supported'
        & $check 'edge log time' (ConvertFrom-EdgeLogLine -Line $edgeLine -Year 2026) (([DateTimeOffset]$localTime).ToUniversalTime())
        & $check 'edge log other line' (ConvertFrom-EdgeLogLine -Line 'plain text' -Year 2026) ''

        # Agent status: fresh, stale, missing, dead pid.
        $now = $t0.AddSeconds(100)
        $alive = { param($AgentPid) $AgentPid -eq 7 }
        $good = [pscustomobject]@{ pid = 7; ready = $true; stopped = $false; heartbeatUtc = $now.AddSeconds(-2).ToString('o') }
        & $check 'agent status fresh' (Test-AgentStatus -Status $good -Now $now -IsAlive $alive) ''
        $stale = [pscustomobject]@{ pid = 7; ready = $true; stopped = $false; heartbeatUtc = $now.AddSeconds(-30).ToString('o') }
        & $check 'agent status stale' ((Test-AgentStatus -Status $stale -Now $now -IsAlive $alive) -like '*30 s old*') $true
        & $check 'agent status missing' ((Test-AgentStatus -Status $null -Now $now -IsAlive $alive) -like '*-Install*') $true
        $dead = [pscustomobject]@{ pid = 8; ready = $true; stopped = $false; heartbeatUtc = $now.ToString('o') }
        & $check 'agent status dead pid' ((Test-AgentStatus -Status $dead -Now $now -IsAlive $alive) -like '*pid 8*') $true

        # Profile match as in BrowserLaunch.CommandLineMatchesProfile.
        & $check 'profile match' (Test-UsesProfile -CommandLine '"msedge.exe" --user-data-dir="C:\p\netflix\" --type=gpu' -Dir 'C:\p\netflix') $true
        & $check 'profile subdirectory' (Test-UsesProfile -CommandLine 'msedge.exe --user-data-dir=C:\p\netflix\child' -Dir 'C:\p\netflix') $false

        # WPR save path of the elevated agent: only an .etl inside its wpr folder.
        & $check 'wpr path inside' (Test-WprSavePath -Path 'C:\b\wpr\trial-3.etl' -WprDir 'C:\b\wpr') $true
        & $check 'wpr path elsewhere' (Test-WprSavePath -Path 'C:\Windows\System32\x.etl' -WprDir 'C:\b\wpr') $false
        & $check 'wpr path climbs out' (Test-WprSavePath -Path 'C:\b\wpr\..\x.etl' -WprDir 'C:\b\wpr') $false
        & $check 'wpr path sibling prefix' (Test-WprSavePath -Path 'C:\b\wpr2\x.etl' -WprDir 'C:\b\wpr') $false
        & $check 'wpr path not etl' (Test-WprSavePath -Path 'C:\b\wpr\x.ps1' -WprDir 'C:\b\wpr') $false
        & $check 'wpr path empty' (Test-WprSavePath -Path '' -WprDir 'C:\b\wpr') $false

        # Report: a missing trial is code 1; a trial with a marker gets fragments from every source.
        & $check 'report without files' (Invoke-Report -Paths $paths -TrialNumber 5 -MediaStationLogs $logs 6>$null) 1
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'start'; number = 1; kind = 'd'; variant = 'd'; start = 'cold'; utc = (& $iso 35); computer = 'TEST'; seconds = 20 })
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'step'; number = 1; utc = (& $iso 37); step = 'edgeStarted'; detail = 'pid 99' })
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'step'; number = 1; utc = (& $iso 39); step = 'cdp Page.reload'; detail = 'ok True' })
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'stop'; number = 1; kind = 'd'; utc = (& $iso 55); files = [ordered]@{ events = 'x' }; problems = @() })
        Add-Jsonl -Path (Join-Path $dir 'trial-1-cdp.jsonl') -Record ([ordered]@{ utc = (& $iso 40); method = 'Page.frameNavigated'; mainFrame = $true; detail = '' })
        Add-Jsonl -Path (Join-Path $dir 'trial-1-cdp.jsonl') -Record ([ordered]@{ utc = (& $iso 70); method = 'Runtime.bindingCalled'; mainFrame = $false; detail = '' })
        # Trial 0 ends at +20 s (clips the 30 s lead of trial 1); trial 2 starts at +100 s, inside trial 1's 120 s tail.
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'start'; number = 0; kind = 'b'; utc = (& $iso 0); computer = 'TEST'; seconds = 10 })
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'stop'; number = 0; kind = 'b'; utc = (& $iso 20); files = [ordered]@{}; problems = @() })
        Add-Jsonl -Path $paths.Trials -Record ([ordered]@{ event = 'start'; number = 2; kind = 'a-warm'; utc = (& $iso 100); computer = 'TEST'; seconds = 20 })
        [System.IO.File]::AppendAllText($paths.Markers, ('{{"utc":"{0}","key":"Pause","meaning":"powrot","source":"GetAsyncKeyState"}}' -f (& $iso 110)) + "`n", $script:Utf8)
        $logLines = @(
            ('{{"ts":"{0}","level":"info","src":"browser","msg":"appLaunch","data":{{"appId":"netflix","pid":11}}}}' -f (& $iso 36)),
            ('{{"ts":"{0}","level":"info","src":"window","msg":"windowCommand","data":{{"type":"ActivateWindow","result":"completed"}}}}' -f (& $iso 40)),
            ('{{"ts":"{0}","level":"info","src":"window","msg":"windowCommand","data":{{"type":"MinimizeWindow"}}}}' -f (& $iso 41)),
            ('{{"ts":"{0}","level":"info","src":"browser","msg":"pageScreen","data":{{"appId":"netflix","name":"profiles"}}}}' -f (& $iso 60)),
            ('{{"ts":"{0}","level":"info","src":"browser","msg":"pageScreen","data":{{"appId":"netflix","name":"browse"}}}}' -f (& $iso 105)))
        [System.IO.File]::WriteAllText((Join-Path $logs 'mediastation-2026-11-07.jsonl'), (($logLines -join "`n") + "`n"), $script:Utf8)
        $edgeLocal = $t0.AddSeconds(44).ToLocalTime()
        $edgeText = '[1:2:{0}:ERROR:display.cc(1)] display lost' -f $edgeLocal.ToString('MMdd/HHmmss.fff', $script:Inv)
        [System.IO.File]::WriteAllText((Join-Path $dir 'trial-1-edge.log'), ($edgeText + "`r`ncontinued`r`n"), $script:Utf8)
        $script:EventReader = { param($From, $To) [pscustomobject]@{ events = @([pscustomobject]@{ _utc = $t0.AddSeconds(43); log = 'System'; provider = 'Display'; id = 4101; level = 'Warning'; message = 'driver stopped responding' } | Where-Object { $_._utc -ge $From -and $_._utc -le $To }); skipped = @() } }
        & $check 'report of trial 1' (Invoke-Report -Paths $paths -TrialNumber 1 -MediaStationLogs $logs 6>$null) 0
        $text = [System.IO.File]::ReadAllText((Join-Path $dir 'report-1.txt'))
        & $check 'report markers' ($text -like '*Markers 2*') $true
        & $check 'report marker fragment' ($text -like '*== Marker 1: ScrollLock (zanik) at 10:00:42.000Z*') $true
        & $check 'report mode change' ($text -like '*MODE CHANGE 10:00:42.000Z*') $true
        & $check 'report key entries' ($text -like '*key entries 3*') $true
        & $check 'report has ActivateWindow' ($text -like '*windowCommand {"type":"ActivateWindow"*') $true
        & $check 'report leaves out other windowCommand in key entries' (([regex]::Matches($text, 'MinimizeWindow')).Count) 2
        & $check 'report windows event' ($text -like '*System Display 4101 Warning: driver stopped responding*') $true
        & $check 'report edge log' ($text -like '*display lost*continued*') $true
        & $check 'report leaves out trial 2' ($text -like '*browse*') $false
        & $check 'report header names variant and start' ($text -like '*Trial 1 (d, variant d, start cold)*') $true
        & $check 'report lists the steps' ($text -like '*step 10:00:37.000Z edgeStarted: pid 99*step 10:00:39.000Z cdp Page.reload: ok True*') $true
        & $check 'report cdp event near the marker' ($text -like '*cdp events:*10:00:40.000Z Page.frameNavigated (main frame)*') $true
        & $check 'report leaves out cdp events outside +-10 s' ($text -like '*Runtime.bindingCalled*') $false
        & $check 'report steps near the marker' ($text -like '*trial steps:*10:00:37.000Z edgeStarted*') $true
        $info = Get-Trial -TrialsPath $paths.Trials -TrialNumber 1
        & $check 'marker window clipped by the next trial' (Format-Utc $info.markerTo) '10:01:40.000Z'
        & $check 'marker window clipped by the previous trial' (Format-Utc $info.markerFrom) '10:00:20.000Z'
        & $check 'report leaves out the marker of trial 2' ($text -like '*10:01:50*') $false
        $info2 = Get-Trial -TrialsPath $paths.Trials -TrialNumber 2
        & $check 'marker window starts 30 s early' (Format-Utc $info2.markerFrom) '10:01:10.000Z'
        & $check 'marker window of an unfinished trial ends 120 s after its planned end' (Format-Utc $info2.markerTo) '10:04:00.000Z'
    }
    finally {
        $script:EventReader = $null
        Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue
    }

    # The native sampler compiles and answers (no window is touched).
    try {
        Initialize-Native
        $rows = $null
        $rc = [Bug23.Display]::Query([ref]$rows)
        Write-Host ("ok  QueryDisplayConfig rc {0}, paths {1}" -f $rc, @($rows).Count)
        & $check 'process tree has its root' ([Bug23.Win]::Tree($PID).Contains($PID)) $true
        $parentPid = [int](Get-CimInstance Win32_Process -Filter "ProcessId=$PID").ParentProcessId
        & $check 'process tree of the parent has this process' ([Bug23.Win]::Tree($parentPid).Contains($PID)) $true
        & $check 'no browser window in this tree' ([Bug23.Win]::FindBrowserWindow($PID)) 0
        Write-Host ("ok  foreground now: {0}" -f [Bug23.Win]::Foreground())
    }
    catch { $failures.Add("native sampler: $($_.Exception.Message)") }

    if ($failures.Count -gt 0) {
        foreach ($f in $failures) { Write-Host "FAIL $f" -ForegroundColor Red }
        return 1
    }
    Write-Host 'PASS: bug23-monitor self-test' -ForegroundColor Green
    return 0
}

# ---------------------------------------------------------------------------------------------------------------------
# Entry.
# ---------------------------------------------------------------------------------------------------------------------

if ($SelfTest) { exit (Invoke-SelfTest) }
if ($Agent) { Invoke-AgentMode }
if ($Install) { Invoke-InstallMode }
if ($Uninstall) { Invoke-UninstallMode }
if ($ArmCold) { Invoke-ArmColdMode }
if ($ColdRun) { Invoke-ColdRun }
if ($Report) { exit (Invoke-Report -Paths (Get-Paths -Base $Root) -TrialNumber $Number -MediaStationLogs $LogsDir) }
if ($Trial) {
    $resolved = Resolve-TrialKind -Mode 'Trial' -Value $Kind
    if ($resolved.error) { Write-Host $resolved.error -ForegroundColor Yellow; exit 2 }
    Invoke-TrialRun -Paths (Get-Paths -Base $Root) -TrialNumber $Number -Variant $resolved.variant -Start $resolved.start -TrialKind $resolved.kind -TrialSeconds $Seconds -MediaStationExe $MediaStation -Extra $ExtraEdgeArgs
}
Write-Host 'one of -Install, -Trial, -ArmCold, -Report, -Uninstall or -SelfTest is required (see the help at the top)'
exit 1
