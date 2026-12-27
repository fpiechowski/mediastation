using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using MediaStation.App.Platform.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.Shell.PropertiesSystem;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Adapter <see cref="IWindowApi"/> na CsWin32 (AD-15): jedyne miejsce z P/Invoke okien WindowManagera.
/// Operacje na cudzych oknach idą przez <c>ShowWindowAsync</c> i <c>SWP_ASYNCWINDOWPOS</c>, więc zawieszone okno
/// (także shell z zawieszonym UI) nie blokuje wątku WindowManagera.
/// </summary>
internal sealed class Win32WindowApi : IWindowApi
{
    private static HWND ToHandle(long hwnd) => new((nint)hwnd);

    public bool IsWindow(long hwnd) => PInvoke.IsWindow(ToHandle(hwnd));

    public bool IsIconic(long hwnd) => PInvoke.IsIconic(ToHandle(hwnd));

    public bool IsVisible(long hwnd) => PInvoke.IsWindowVisible(ToHandle(hwnd));

    public unsafe string? AppUserModelId(long hwnd)
    {
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            if (PInvoke.SHGetPropertyStoreForWindow(ToHandle(hwnd), &iid, out var raw).Failed)
            {
                return null;
            }

            var store = (IPropertyStore)raw;
            try
            {
                var key = PInvoke.PKEY_AppUserModel_ID;
                store.GetValue(&key, out var value);
                try
                {
                    if (PInvoke.PropVariantToStringAlloc(value, out var text).Failed)
                    {
                        return null;
                    }

                    var id = text.ToString();
                    Marshal.FreeCoTaskMem((IntPtr)text.Value);
                    return string.IsNullOrEmpty(id) ? null : id;
                }
                finally
                {
                    PInvoke.PropVariantClear(ref value);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(store);
            }
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or InvalidCastException or UnauthorizedAccessException or IOException)
        {
            // A window that is gone, or that refuses the read, has no id.
            return null;
        }
    }

    public unsafe bool IsCloaked(long hwnd)
    {
        int cloaked = 0;
        return PInvoke.DwmGetWindowAttribute(ToHandle(hwnd), DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(int)).Succeeded && cloaked != 0;
    }

    public unsafe bool IsChromiumKiosk(long hwnd)
    {
        Span<char> name = stackalloc char[64];
        var length = PInvoke.GetClassName(ToHandle(hwnd), name);
        return length > 0
            && new string(name[..length]).StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal);
    }

    public bool ShowAsync(long hwnd, WindowShow show)
    {
        // Minimizing never uses SW_HIDE, which takes a browser window off the taskbar and out of sight (AD-5). The window on top gets
        // SW_MINIMIZE (it hands the foreground over itself), every other window SW_SHOWMINNOACTIVE.
        var command = show switch
        {
            WindowShow.Restore => SHOW_WINDOW_CMD.SW_RESTORE,
            WindowShow.RestoreNoActivate => SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE,
            WindowShow.Show => SHOW_WINDOW_CMD.SW_SHOW,
            WindowShow.Minimize => SHOW_WINDOW_CMD.SW_MINIMIZE,
            WindowShow.MinimizeNoActivate => SHOW_WINDOW_CMD.SW_SHOWMINNOACTIVE,
            WindowShow.HideOsk => SHOW_WINDOW_CMD.SW_HIDE,
            _ => throw new ArgumentOutOfRangeException(nameof(show)),
        };

        return PInvoke.ShowWindowAsync(ToHandle(hwnd), command);
    }

    public bool RaiseAsync(long hwnd) => PInvoke.SetWindowPos(
        ToHandle(hwnd),
        default,
        0,
        0,
        0,
        0,
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE
            | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
            | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE
            | SET_WINDOW_POS_FLAGS.SWP_ASYNCWINDOWPOS);

    public bool ShowOskWindow(long hwnd) => PInvoke.SetWindowPos(
        ToHandle(hwnd),
        HWND.HWND_TOPMOST,
        0,
        0,
        0,
        0,
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE
            | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
            | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE
            | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER
            | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW
            | SET_WINDOW_POS_FLAGS.SWP_ASYNCWINDOWPOS);

    public bool SetForeground(long hwnd) => PInvoke.SetForegroundWindow(ToHandle(hwnd));

    public bool SimulateAlt() => KeyInjector.TrySendKey(0x12);

    public unsafe bool SetForegroundAttached(long hwnd)
    {
        var target = ToHandle(hwnd);
        var foreground = PInvoke.GetForegroundWindow();
        if (foreground.IsNull)
        {
            return PInvoke.SetForegroundWindow(target);
        }

        uint foregroundPid;
        var foregroundThread = PInvoke.GetWindowThreadProcessId(foreground, &foregroundPid);
        var currentThread = PInvoke.GetCurrentThreadId();
        if (foregroundThread == 0 || foregroundThread == currentThread)
        {
            return PInvoke.SetForegroundWindow(target);
        }

        var attached = PInvoke.AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            return PInvoke.SetForegroundWindow(target);
        }
        finally
        {
            if (attached)
            {
                PInvoke.AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    public ForegroundWindow GetForeground() => Describe(PInvoke.GetForegroundWindow());

    /// <summary>
    /// Opis okna dla obserwacji foreground: okno <c>GA_ROOT</c> i PID jego procesu. Które okno opisać, decyduje wołający:
    /// <see cref="ForegroundReporter"/> woli <c>GetForegroundWindow</c> od okna ze zdarzenia haka.
    /// </summary>
    public static unsafe ForegroundWindow Describe(HWND hwnd)
    {
        if (hwnd.IsNull)
        {
            return new ForegroundWindow(0, 0);
        }

        var root = PInvoke.GetAncestor(hwnd, GET_ANCESTOR_FLAGS.GA_ROOT);
        if (root.IsNull)
        {
            root = hwnd;
        }

        uint pid;
        var thread = PInvoke.GetWindowThreadProcessId(root, &pid);
        return new ForegroundWindow((long)(nint)root.Value, thread == 0 ? 0 : (int)pid);
    }

    public unsafe IReadOnlyList<WindowInfo> EnumerateTopLevel()
    {
        var windows = new List<WindowInfo>();
        PInvoke.EnumWindows(
            (hwnd, _) =>
            {
                uint pid;
                if (PInvoke.GetWindowThreadProcessId(hwnd, &pid) == 0)
                {
                    return true;
                }

                Span<char> name = stackalloc char[256];
                var length = PInvoke.GetClassName(hwnd, name);
                var className = length > 0 ? new string(name[..length]) : string.Empty;
                var owner = PInvoke.GetWindow(hwnd, GET_WINDOW_CMD.GW_OWNER);
                windows.Add(new WindowInfo((long)(nint)hwnd.Value, (int)pid, className, PInvoke.IsWindowVisible(hwnd), !owner.IsNull));
                return true;
            },
            default);

        return windows;
    }
}
