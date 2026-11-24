using System.Runtime.InteropServices;
using System.Text.Json;

namespace SdlAppStandIn;

/// <summary>
/// Stand-in for the Moonlight stream window (ticket 10.5): one borderless, black, top-level window of the class <c>SDL_app</c> that covers the
/// primary monitor, with no owner. It writes one JSON line per event to <c>standin-events.jsonl</c> next to the exe:
/// <c>start {pid, args}</c>, <c>key {vk}</c> (once per key press, auto-repeat ignored), <c>activate {active}</c> and <c>close {ignored}</c>.
/// <c>WM_CLOSE</c> destroys the window and ends the process with exit code 0. It has no audio.
/// Ticket 10.6 adds the <c>quit</c> side of Moonlight, so the product's Close can be checked without a game host. The product builds the arguments
/// (<c>stream ...</c>, <c>quit &lt;host&gt;</c>), so a mode comes from the environment variable <c>SDL_APP_STANDIN_MODE</c>, which MediaStation passes on:
/// <list type="bullet">
/// <item>No mode: <c>quit &lt;host&gt;</c> opens no window, logs <c>quit {pid, args}</c>, sets the named event <c>Local\MediaStation.SdlAppStandIn.Quit</c> and
/// lives until it is killed (the real client does not end by itself, spike S11). A <c>stream</c> instance resets the event at its start, and on the signal logs
/// <c>quitReceived {ignored:false}</c> and ends its window without a <c>close</c> event.</item>
/// <item><c>ignore-close</c>: the <c>stream</c> instance ignores the signal (<c>quitReceived {ignored:true}</c>) and <c>WM_CLOSE</c> (<c>close {ignored:true}</c>), so only a kill ends it.</item>
/// <item><c>quit-fails</c>: <c>quit &lt;host&gt;</c> logs <c>quit</c> and ends with exit code 3 without the signal.</item>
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
    private const string QuitEventName = @"Local\MediaStation.SdlAppStandIn.Quit";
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
        EventWaitHandle? quitEvent = null;
        if (listenForQuit)
        {
            // Reset before the window exists, so the signal of an earlier session cannot end this one.
            quitEvent = new EventWaitHandle(false, EventResetMode.ManualReset, QuitEventName);
            quitEvent.Reset();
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

        while (GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            _ = TranslateMessage(ref message);
            _ = DispatchMessageW(ref message);
        }

        return 0;
    }

    private static volatile bool _ignoreClose;

    /// <summary><c>quit &lt;host&gt;</c>: no window; in the default mode it signals the <c>stream</c> instance and then lives until it is killed.</summary>
    private static int RunQuit(string[] args, string mode)
    {
        Log("quit", ("pid", Environment.ProcessId), ("args", args));
        if (mode == "quit-fails")
        {
            return 3;
        }

        using var quitEvent = new EventWaitHandle(false, EventResetMode.ManualReset, QuitEventName);
        quitEvent.Set();
        Thread.Sleep(Timeout.Infinite);
        return 0;
    }

    private static void WatchQuit(EventWaitHandle quitEvent, IntPtr hwnd)
    {
        quitEvent.WaitOne();
        Log("quitReceived", ("ignored", _ignoreClose));
        if (!_ignoreClose)
        {
            _ = PostMessageW(hwnd, WmQuitSignal, IntPtr.Zero, IntPtr.Zero);
        }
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

    [DllImport("gdi32.dll")]
    private static extern IntPtr GetStockObject(int index);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? name);
}
