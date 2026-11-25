using System.Runtime.InteropServices;
using System.Text.Json;

namespace SdlAppStandIn;

/// <summary>
/// Stand-in for the Moonlight stream window (ticket 10.5): one borderless, black, top-level window of the class <c>SDL_app</c> that covers the
/// primary monitor, with no owner. It writes one JSON line per event to <c>standin-events.jsonl</c> next to the exe:
/// <c>start {pid, args}</c>, <c>key {vk}</c> (once per key press, auto-repeat ignored), <c>activate {active}</c> and <c>close {ignored}</c>.
/// <c>WM_CLOSE</c> destroys the window and ends the process with exit code 0. It has no audio, except as the ticket 10.11 variable below asks.
/// Ticket 10.11: when <c>SDL_APP_STANDIN_TONE</c> names an existing <c>audio-probe.exe</c> (tools/audio-probe), a <c>stream</c> instance starts
/// <c>audio-probe tone</c> as its child, in a job object that kills it when this process ends, and logs <c>tone {pid}</c>. That is the audio session of
/// the stand-in, so tools/check-audio-tiles.ps1 can check the mute rule without a stream host. Without the variable nothing changes.
/// Ticket 10.6 adds the <c>quit</c> side of Moonlight, so the product's Close can be checked without a game host. The product builds the arguments
/// (<c>stream ...</c>, <c>quit &lt;host&gt;</c>), so a mode comes from the environment variable <c>SDL_APP_STANDIN_MODE</c>, which MediaStation passes on:
/// <list type="bullet">
/// <item>No mode: <c>quit &lt;host&gt;</c> opens no window, logs <c>quit {pid, args}</c>, sets the named event <c>Local\MediaStation.SdlAppStandIn.Quit</c> and
/// lives until it is killed (the real client does not end by itself, spike S11). A <c>stream</c> instance resets the event at its start, and on the signal logs
/// <c>quitReceived {ignored:false}</c> and ends its window without a <c>close</c> event.</item>
/// <item><c>ignore-close</c>: the <c>stream</c> instance ignores the signal (<c>quitReceived {ignored:true}</c>) and <c>WM_CLOSE</c> (<c>close {ignored:true}</c>), so only a kill ends it.</item>
/// <item><c>quit-fails</c>: <c>quit &lt;host&gt;</c> logs <c>quit</c> and ends with exit code 3 without the signal.</item>
/// <item>Ticket 10.13 (DW-309), the two ways the real client behaves after the host answered <c>quit</c>. <c>linger</c>: the <c>stream</c> instance
/// logs <c>quitReceived {ignored:false}</c>, destroys its window, logs <c>linger {pid}</c> and stays alive without a window (like the real client with its Qt
/// error window) until it is killed; <c>PostQuitMessage</c> is not called. <c>wait-quit</c>: the <c>quit</c> instance owns the named mutex
/// <c>Local\MediaStation.SdlAppStandIn.QuitAlive</c> for its whole life, writes <c>%TEMP%\Moonlight-&lt;unix s&gt;-standin.log</c> with the host's answer line
/// (the format of the real log, one second after its start), logs <c>quitLog {path}</c>, sets the event and lives until it is killed; the <c>stream</c> instance
/// logs <c>quitReceived {ignored:false}</c>, waits until that mutex is free or abandoned (the end of <c>quit</c>), logs <c>quitEnded</c> and destroys its window.</item>
/// </list>
/// </summary>
internal static class Program
{
    private const string ClassName = "SDL_app";
    private const uint WsPopup = 0x80000000;
    private const uint WsVisible = 0x10000000;
    private const uint WsMinimizeBox = 0x00020000;
    private const uint WmDestroy = 0x0002;
    private const uint WmActivate = 0x0006;
    private const uint WmClose = 0x0010;
    private const uint WmQuitSignal = 0x8001;
    private const string ModeVariable = "SDL_APP_STANDIN_MODE";
    private const string ToneVariable = "SDL_APP_STANDIN_TONE";
    private const string QuitEventName = @"Local\MediaStation.SdlAppStandIn.Quit";
    private const string QuitAliveMutexName = @"Local\MediaStation.SdlAppStandIn.QuitAlive";
    private const uint WmKeyDown = 0x0100;
    private const uint WmSysKeyDown = 0x0104;
    private const int BlackBrush = 4;
    private const uint MonitorDefaultToPrimary = 1;

    private static readonly string EventsPath = Path.Combine(AppContext.BaseDirectory, "standin-events.jsonl");
    private static readonly object EventsLock = new();

    // Held in a static so the delegate is not collected while the window exists.
    private static readonly WndProc WindowProc = Proc;

    [STAThread]
    private static int Main(string[] args)
    {
        // -4 = DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2: the window covers the physical pixels of the monitor, as SDL does.
        _ = SetProcessDpiAwarenessContext(new IntPtr(-4));
        Log("start", ("pid", Environment.ProcessId), ("args", args));
        var mode = Environment.GetEnvironmentVariable(ModeVariable) ?? string.Empty;
        if (args.Length > 0 && args[0] == "quit")
        {
            return RunQuit(args, mode);
        }

        var listenForQuit = args.Length > 0 && args[0] == "stream";
        _ignoreClose = mode == "ignore-close";
        _linger = mode == "linger";
        EventWaitHandle? quitEvent = null;
        if (listenForQuit)
        {
            // Reset before the window exists, so the signal of an earlier session cannot end this one.
            quitEvent = new EventWaitHandle(false, EventResetMode.ManualReset, QuitEventName);
            quitEvent.Reset();
            if (mode == "wait-quit")
            {
                // A handle from the start, so the mutex outlives the `quit` instance and its end is seen as an abandoned mutex.
                _quitAlive = new Mutex(false, QuitAliveMutexName);
            }
        }

        var instance = GetModuleHandleW(null);
        var windowClass = new WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(WindowProc),
            hInstance = instance,
            hbrBackground = GetStockObject(BlackBrush),
            lpszClassName = ClassName,
        };
        if (RegisterClassExW(ref windowClass) == 0)
        {
            return 2;
        }

        var monitor = MonitorFromPoint(new Point { X = 0, Y = 0 }, MonitorDefaultToPrimary);
        var info = new MonitorInfo { cbSize = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(monitor, ref info))
        {
            return 3;
        }

        var hwnd = CreateWindowExW(
            0,
            ClassName,
            "SDL_app stand-in",
            WsPopup | WsVisible | WsMinimizeBox,
            info.rcMonitor.Left,
            info.rcMonitor.Top,
            info.rcMonitor.Right - info.rcMonitor.Left,
            info.rcMonitor.Bottom - info.rcMonitor.Top,
            IntPtr.Zero,
            IntPtr.Zero,
            instance,
            IntPtr.Zero);
        if (hwnd == IntPtr.Zero)
        {
            return 4;
        }

        if (quitEvent is not null)
        {
            var watcher = new Thread(() => WatchQuit(quitEvent, hwnd)) { IsBackground = true };
            watcher.Start();
        }

        if (listenForQuit)
        {
            StartTone();
        }

        while (GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            _ = TranslateMessage(ref message);
            _ = DispatchMessageW(ref message);
        }

        return 0;
    }

    // Kept in statics: the job handle must live as long as this process, because closing it ends the tone process.
    private static IntPtr _toneJob;
    private static System.Diagnostics.Process? _toneProcess;

    /// <summary>Ticket 10.11: starts <c>audio-probe tone</c> as a child in a kill-on-close job when <c>SDL_APP_STANDIN_TONE</c> names the exe.</summary>
    private static void StartTone()
    {
        var path = Environment.GetEnvironmentVariable(ToneVariable);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            StartToneProcess(path);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            // The tone is a side feature: a failure must not take down the window the other checks rely on.
            Log("toneFailed", ("reason", ex.Message));
        }
    }

    private static void StartToneProcess(string path)
    {
        _toneJob = CreateJobObjectW(IntPtr.Zero, null);
        if (_toneJob == IntPtr.Zero)
        {
            Log("toneFailed", ("reason", $"CreateJobObjectW {Marshal.GetLastWin32Error()}"));
            return;
        }

        var limits = new JobObjectExtendedLimitInformation();
        limits.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
        var size = Marshal.SizeOf<JobObjectExtendedLimitInformation>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(limits, buffer, false);
            if (!SetInformationJobObject(_toneJob, JobObjectExtendedLimitInformationClass, buffer, (uint)size))
            {
                Log("toneFailed", ("reason", $"SetInformationJobObject {Marshal.GetLastWin32Error()}"));
                return;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        var start = new System.Diagnostics.ProcessStartInfo(path, "tone --seconds 3600") { UseShellExecute = false, CreateNoWindow = true };
        _toneProcess = System.Diagnostics.Process.Start(start);
        if (_toneProcess is null || !AssignProcessToJobObject(_toneJob, _toneProcess.Handle))
        {
            var reason = $"AssignProcessToJobObject {Marshal.GetLastWin32Error()}";
            // Not in the job, so nothing would end it with this process: end it here.
            try { _toneProcess?.Kill(); } catch (InvalidOperationException) { }
            Log("toneFailed", ("reason", reason));
            return;
        }

        Log("tone", ("pid", _toneProcess.Id));
    }

    private static volatile bool _ignoreClose;
    private static volatile bool _linger;
    private static Mutex? _quitAlive;

    /// <summary><c>quit &lt;host&gt;</c>: no window; in the default mode it signals the <c>stream</c> instance and then lives until it is killed.</summary>
    private static int RunQuit(string[] args, string mode)
    {
        Log("quit", ("pid", Environment.ProcessId), ("args", args));
        if (mode == "quit-fails")
        {
            return 3;
        }

        if (mode == "wait-quit")
        {
            return RunQuitThatTheClientWaitsFor();
        }

        using var quitEvent = new EventWaitHandle(false, EventResetMode.ManualReset, QuitEventName);
        quitEvent.Set();
        Thread.Sleep(Timeout.Infinite);
        return 0;
    }

    /// <summary>Ticket 10.13: <c>quit</c> of the <c>wait-quit</c> mode: owns the mutex, answers in a log file after a second, signals and lives until it is killed.</summary>
    private static int RunQuitThatTheClientWaitsFor()
    {
        using var alive = new Mutex(false, QuitAliveMutexName);
        alive.WaitOne();
        var path = Path.Combine(Path.GetTempPath(), $"Moonlight-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}-standin.log");
        File.WriteAllText(path, "00:00:00 - Qt Info: Stand-in quit started\n");
        Log("quitLog", ("path", path));
        Thread.Sleep(1000);
        File.AppendAllText(path, "00:00:01 - Qt Info: Quit response: \"<?xml version=\\\"1.0\\\" encoding=\\\"utf-8\\\"?>\\n<root status_code=\\\"200\\\"><cancel>1</cancel></root>\"\n");
        using var quitEvent = new EventWaitHandle(false, EventResetMode.ManualReset, QuitEventName);
        quitEvent.Set();
        Thread.Sleep(Timeout.Infinite);
        return 0;
    }

    private static void WatchQuit(EventWaitHandle quitEvent, IntPtr hwnd)
    {
        quitEvent.WaitOne();
        Log("quitReceived", ("ignored", _ignoreClose));
        if (_ignoreClose)
        {
            return;
        }

        if (_quitAlive is { } alive)
        {
            // The client of the `wait-quit` mode ends only when `quit` has ended: the mutex of that process is then abandoned (or free).
            try
            {
                alive.WaitOne();
            }
            catch (AbandonedMutexException)
            {
                // The `quit` process was killed while it owned the mutex: that is the end this client waits for.
            }

            Log("quitEnded");
        }

        _ = PostMessageW(hwnd, WmQuitSignal, IntPtr.Zero, IntPtr.Zero);
    }

    private static IntPtr Proc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        switch (message)
        {
            case WmKeyDown or WmSysKeyDown:
                // Bit 30 of lParam is set for a repeated key-down: one press is one event.
                if (((long)lParam & (1L << 30)) == 0)
                {
                    Log("key", ("vk", (int)(long)wParam));
                }

                break;
            case WmActivate:
                Log("activate", ("active", ((long)wParam & 0xFFFF) != 0));
                break;
            case WmClose:
                Log("close", ("ignored", _ignoreClose));
                if (!_ignoreClose)
                {
                    _ = DestroyWindow(hwnd);
                }

                return IntPtr.Zero;
            case WmQuitSignal:
                _ = DestroyWindow(hwnd);
                return IntPtr.Zero;
            case WmDestroy:
                if (_linger)
                {
                    // The real client keeps its process (and a Qt error window) after the stream window is gone; no WM_QUIT, so only a kill ends it.
                    Log("linger", ("pid", Environment.ProcessId));
                    return IntPtr.Zero;
                }

                PostQuitMessage(0);
                return IntPtr.Zero;
            default:
                break;
        }

        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    private static void Log(string kind, params (string Name, object? Value)[] fields)
    {
        var record = new Dictionary<string, object?>
        {
            ["utc"] = DateTimeOffset.UtcNow.ToString("o"),
            ["event"] = kind,
        };
        foreach (var (name, value) in fields)
        {
            record[name] = value;
        }

        var line = JsonSerializer.Serialize(record) + "\n";
        lock (EventsLock)
        {
            // Shared for reading and writing: the check reads the file while the window runs.
            using var stream = new FileStream(EventsPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
            writer.Write(line);
        }
    }

    private delegate IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public Point pt;
        public uint lPrivate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassExW(ref WndClassEx windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(
        uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessageW(out Msg message, IntPtr hwnd, uint min, uint max);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessageW(ref Msg message);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int exitCode);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

    private const uint JobObjectLimitKillOnJobClose = 0x00002000;
    private const int JobObjectExtendedLimitInformationClass = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObjectW(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [DllImport("gdi32.dll")]
    private static extern IntPtr GetStockObject(int index);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? name);
}
