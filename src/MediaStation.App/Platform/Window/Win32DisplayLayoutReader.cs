using System;
using System.Runtime.InteropServices;
using MediaStation.App.Platform.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// Reads <see cref="DisplayLayout"/> from Win32 (DW-40): the monitor of the shell window, the DPI of the shell, the shell window and the root of the window in front,
/// in physical pixels (<see cref="PerMonitorDpiScope"/>, AD-8 "Przestrzeń współrzędnych"; App is PerMonitorV2, AD-2). The DPI of the shell (<c>shellDpi</c>) is the DPI of the
/// monitor of the shell window at the time of the read, not the system DPI of the logon (AD-15). Each field is read alone, so a failed call leaves that field
/// <c>null</c> and the others stay. Call it on the window's thread. Carries no window title and no path (AD-13).
/// </summary>
internal static class Win32DisplayLayoutReader
{
    public static DisplayLayout Read(long shellHwnd)
    {
        using var dpiScope = PerMonitorDpiScope.Enter();
        var shell = shellHwnd == 0 ? default : new HWND((nint)shellHwnd);
        return new DisplayLayout(
            Safe(() => MonitorRect(shell)),
            Safe(() => ShellDpi(shell)),
            Safe(() => WindowRect(shell)),
            Safe(ForegroundWindow));
    }

    private static T? Safe<T>(Func<T?> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return default;
        }
    }

    private static DisplayRect? MonitorRect(HWND shell)
    {
        if (shell.IsNull)
        {
            return null;
        }

        var monitor = PInvoke.MonitorFromWindow(shell, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        if (monitor.IsNull)
        {
            return null;
        }

        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (!PInvoke.GetMonitorInfo(monitor, ref info))
        {
            return null;
        }

        var rect = info.rcMonitor;
        return new DisplayRect(rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top);
    }

    private static int? ShellDpi(HWND shell)
    {
        if (shell.IsNull || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393))
        {
            return null;
        }

        var dpi = PInvoke.GetDpiForWindow(shell);
        return dpi == 0 ? null : (int)dpi;
    }

    private static DisplayRect? WindowRect(HWND window)
    {
        if (window.IsNull || !PInvoke.GetWindowRect(window, out var rect))
        {
            return null;
        }

        return new DisplayRect(rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top);
    }

    private static unsafe DisplayForeground? ForegroundWindow()
    {
        var foreground = PInvoke.GetForegroundWindow();
        if (foreground.IsNull)
        {
            return null;
        }

        var root = PInvoke.GetAncestor(foreground, GET_ANCESTOR_FLAGS.GA_ROOT);
        if (root.IsNull)
        {
            root = foreground;
        }

        uint pid;
        if (PInvoke.GetWindowThreadProcessId(root, &pid) == 0)
        {
            return null;
        }

        return new DisplayForeground((long)(nint)root.Value, (int)pid, WindowRect(root));
    }
}
