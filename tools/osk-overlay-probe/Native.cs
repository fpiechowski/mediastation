using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OskOverlayProbe;

/// <summary>Hand-written P/Invoke for the probe (CsWin32 is not worth it outside the product).</summary>
internal static class Native
{
    public const int GwlExStyle = -20;
    public const long WsExTopmost = 0x00000008;
    public const long WsExToolWindow = 0x00000080;
    public const long WsExNoActivate = 0x08000000;

    public const int WmActivate = 0x0006;
    public const int WmSetFocus = 0x0007;
    public const int WmNcActivate = 0x0086;
    public const int WmMouseActivate = 0x0021;
    public const int MaNoActivate = 3;

    public const int WhMouseLl = 14;
    public const uint LlmhfInjected = 0x01;

    public const uint GaRoot = 2;
    public const int SwShowMinNoActive = 7;
    public const int SwRestore = 9;

    public static readonly nint HwndTopmost = -1;
    public const uint SwpNoSize = 0x0001;
    public const uint SwpNoMove = 0x0002;
    public const uint SwpNoActivate = 0x0010;
    public const uint SwpShowWindow = 0x0040;

    public const int SmCxScreen = 0;
    public const int SmCyScreen = 1;

    private const uint InputMouse = 0;
    private const uint InputKeyboard = 1;
    private const uint MouseEventMove = 0x0001;
    private const uint MouseEventLeftDown = 0x0002;
    private const uint MouseEventLeftUp = 0x0004;
    private const uint MouseEventAbsolute = 0x8000;
    private const uint KeyEventKeyUp = 0x0002;
    private const ushort VkMenu = 0x12;

    public delegate nint HookProc(int code, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly object ToJson() => new { left = Left, top = Top, right = Right, bottom = Bottom };
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MsLlHookStruct
    {
        public Point Pt;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeybdInput
    {
        public ushort Vk;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeybdInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public nuint DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string ExeFile;
    }

    private delegate bool EnumWindowsProc(nint hwnd, nint lParam);

    [DllImport("user32.dll")]
    public static extern nint GetWindowLongPtr(nint hwnd, int index);

    [DllImport("user32.dll")]
    public static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(nint hwnd, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetClientRect(nint hwnd, out Rect rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ClientToScreen(nint hwnd, ref Point point);

    [DllImport("user32.dll")]
    public static extern nint WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    public static extern nint GetAncestor(nint hwnd, uint flags);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(nint hwnd);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AttachThreadInput(uint attach, uint attachTo, [MarshalAs(UnmanagedType.Bool)] bool doAttach);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ShowWindowAsync(nint hwnd, int command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(nint hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    public static extern nint GetThreadDpiAwarenessContext();

    [DllImport("user32.dll")]
    public static extern int GetAwarenessFromDpiAwarenessContext(nint context);

    [DllImport("shcore.dll")]
    public static extern int GetProcessDpiAwareness(nint process, out int awareness);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ClipCursor(ref Rect rect);

    [DllImport("user32.dll", EntryPoint = "ClipCursor")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ClipCursorNone(nint zero);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetClipCursor(out Rect rect);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nint SetWindowsHookEx(int id, HookProc proc, nint module, uint thread);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(nint hook);

    [DllImport("user32.dll")]
    public static extern nint CallNextHookEx(nint hook, int code, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern nint GetModuleHandle(string? name);

    [DllImport("gdi32.dll")]
    public static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);

    [DllImport("user32.dll")]
    public static extern int SetWindowRgn(nint hwnd, nint region, [MarshalAs(UnmanagedType.Bool)] bool redraw);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hwnd, StringBuilder name, int max);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32FirstW(nint snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32NextW(nint snapshot, ref ProcessEntry32 entry);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);

    public static nint Root(nint hwnd)
    {
        if (hwnd == 0)
        {
            return 0;
        }

        var root = GetAncestor(hwnd, GaRoot);
        return root == 0 ? hwnd : root;
    }

    public static string ClassName(nint hwnd)
    {
        var name = new StringBuilder(256);
        var length = GetClassName(hwnd, name, name.Capacity);
        return length > 0 ? name.ToString(0, length) : string.Empty;
    }

    public static uint ProcessOf(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid;
    }

    public static (int Width, int Height) Screen() => (GetSystemMetrics(SmCxScreen), GetSystemMetrics(SmCyScreen));

    /// <summary>Absolute move in the caller's coordinate space; normalized so that the target pixel is hit exactly.</summary>
    public static bool MoveCursor(int x, int y, bool leftClick = false)
    {
        var (width, height) = Screen();
        var dx = (int)Math.Ceiling(x * 65536.0 / width);
        var dy = (int)Math.Ceiling(y * 65536.0 / height);
        var inputs = new List<Input> { MouseInputOf(dx, dy, MouseEventMove | MouseEventAbsolute) };
        if (leftClick)
        {
            inputs.Add(MouseInputOf(dx, dy, MouseEventLeftDown | MouseEventAbsolute));
            inputs.Add(MouseInputOf(dx, dy, MouseEventLeftUp | MouseEventAbsolute));
        }

        var array = inputs.ToArray();
        return SendInput((uint)array.Length, array, Marshal.SizeOf<Input>()) == array.Length;
    }

    private static Input MouseInputOf(int dx, int dy, uint flags) =>
        new() { Type = InputMouse, U = new InputUnion { Mouse = new MouseInput { Dx = dx, Dy = dy, Flags = flags } } };

    /// <summary>Product technique (<c>Win32WindowApi.SimulateAlt</c>): an injected Alt lifts the foreground lock.</summary>
    public static bool SimulateAlt()
    {
        var inputs = new[]
        {
            new Input { Type = InputKeyboard, U = new InputUnion { Keyboard = new KeybdInput { Vk = VkMenu } } },
            new Input { Type = InputKeyboard, U = new InputUnion { Keyboard = new KeybdInput { Vk = VkMenu, Flags = KeyEventKeyUp } } },
        };
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    }

    /// <summary>Alt + SetForegroundWindow, then AttachThreadInput as the fallback, as in <c>Win32WindowApi</c>.</summary>
    public static (bool Foreground, string Method) BringToFront(nint hwnd)
    {
        SimulateAlt();
        SetForegroundWindow(hwnd);
        if (WaitForeground(hwnd))
        {
            return (true, "alt");
        }

        var foreground = GetForegroundWindow();
        var foregroundThread = foreground == 0 ? 0 : GetWindowThreadProcessId(foreground, out _);
        var current = GetCurrentThreadId();
        var attached = foregroundThread != 0 && foregroundThread != current && AttachThreadInput(current, foregroundThread, true);
        try
        {
            SetForegroundWindow(hwnd);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(current, foregroundThread, false);
            }
        }

        return (WaitForeground(hwnd), "attach");
    }

    private static bool WaitForeground(nint hwnd)
    {
        for (var i = 0; i < 20; i++)
        {
            if (Root(GetForegroundWindow()) == hwnd)
            {
                return true;
            }

            Thread.Sleep(25);
        }

        return false;
    }

    /// <summary>Largest visible top-level Chromium window of the process: the kiosk window of our own Edge.</summary>
    public static nint FindBrowserWindow(uint pid)
    {
        nint best = 0;
        long bestArea = -1;
        EnumWindows(
            (hwnd, _) =>
            {
                if (ProcessOf(hwnd) == pid && IsWindowVisible(hwnd) && ClassName(hwnd).StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal)
                    && GetWindowRect(hwnd, out var rect))
                {
                    var area = (long)(rect.Right - rect.Left) * (rect.Bottom - rect.Top);
                    if (area > bestArea)
                    {
                        best = hwnd;
                        bestArea = area;
                    }
                }

                return true;
            },
            0);
        return best;
    }

    /// <summary>Process tree below <paramref name="root"/> (WebView2 runs in msedgewebview2.exe children).</summary>
    public static List<(int Pid, string Name)> Descendants(int root)
    {
        var parents = new List<(int Pid, int Parent, string Name)>();
        var snapshot = CreateToolhelp32Snapshot(2, 0);
        if (snapshot == -1)
        {
            return [];
        }

        try
        {
            var entry = new ProcessEntry32 { Size = (uint)Marshal.SizeOf<ProcessEntry32>(), ExeFile = string.Empty };
            if (Process32FirstW(snapshot, ref entry))
            {
                do
                {
                    parents.Add(((int)entry.ProcessId, (int)entry.ParentProcessId, entry.ExeFile));
                }
                while (Process32NextW(snapshot, ref entry));
            }
        }
        finally
        {
            CloseHandle(snapshot);
        }

        var result = new List<(int Pid, string Name)>();
        var frontier = new Queue<int>([root]);
        while (frontier.Count > 0)
        {
            var parent = frontier.Dequeue();
            foreach (var (pid, ppid, name) in parents)
            {
                if (ppid == parent && pid != root && result.TrueForAll(p => p.Pid != pid))
                {
                    result.Add((pid, name));
                    frontier.Enqueue(pid);
                }
            }
        }

        return result;
    }
}
