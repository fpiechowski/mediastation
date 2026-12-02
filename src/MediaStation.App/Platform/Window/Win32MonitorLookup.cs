using System;
using System.Runtime.InteropServices;
using MediaStation.App.Platform.Input;
using MediaStation.App.Shell;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The monitor of a window and its scale, in the space where the keyboard window is placed (AD-9, AD-2, ticket 11.16, DW-236; AD-8 "Przestrzeń współrzędnych"). App is
/// PerMonitorV2, so <c>rcMonitor</c> of <c>GetMonitorInfo</c> is in physical pixels (every call runs in <see cref="PerMonitorDpiScope"/>), and the scale is the
/// <c>GetDpiForWindow</c> of the shell window divided by 96, the scale of the monitor of the shell at the time of the read. <c>rcMonitor</c> divided by that scale is the monitor
/// in the DIPs of a window of that scale, which is the space of the <c>Left</c> and <c>Top</c> of a WPF window only when that window has the same DPI (the rule of
/// <c>Shell/OskWindow</c>). The scale comes from the window that stands on the monitor, not from the keyboard window, which is parked off every screen when it is placed.
/// The same seam gives the primary monitor, for the placement without a monitor of the shell, and the left edge of the virtual screen, for parking the window.
/// Win32 stays here; <c>Shell/OskWindow</c> gets the result through a seam.
/// </summary>
internal static class Win32MonitorLookup
{
    /// <summary>The DPI of 100% scale: <c>GetDpiForWindow</c> divided by this is the scale.</summary>
    private const double BaseDpi = 96;

    /// <summary>
    /// The monitor nearest to <paramref name="hwnd"/> (the shell window) in DIPs, with the scale of that window, or <c>null</c> when the handle is 0 or any call fails
    /// (the caller then falls back to the primary screen and logs it once).
    /// </summary>
    public static OskMonitor? MonitorOf(long hwnd)
    {
        // GetDpiForWindow needs Windows 10 1607 (build 14393); the target machine has 11, and an older one gets the primary screen.
        if (hwnd == 0 || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393))
        {
            return null;
        }

        try
        {
            using var scope = PerMonitorDpiScope.Enter();
            var window = new HWND((nint)hwnd);
            var dpi = PInvoke.GetDpiForWindow(window);
            if (dpi == 0)
            {
                return null;
            }

            var monitor = PInvoke.MonitorFromWindow(window, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
            if (monitor.IsNull)
            {
                return null;
            }

            return MonitorRectangle(monitor, dpi / BaseDpi);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// The primary monitor in DIPs, with its own effective DPI as the scale (<c>GetDpiForMonitor</c>, <c>MDT_EFFECTIVE_DPI</c>), or <c>null</c> when a call fails: the
    /// placement when the shell window gives no monitor (AD-8, <c>Shell/OskWindow</c>), in place of the primary-screen sizes of WPF, which are DIPs of the system DPI.
    /// </summary>
    public static OskMonitor? PrimaryMonitor()
    {
        // The per-monitor context needs Windows 10 1607; the target machine has 11, and an older one has no answer.
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393))
        {
            return null;
        }

        try
        {
            using var scope = PerMonitorDpiScope.Enter();
            var monitor = PInvoke.MonitorFromPoint(default, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
            if (monitor.IsNull)
            {
                return null;
            }

            if (PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpiX, out _).Failed || dpiX == 0)
            {
                return null;
            }

            return MonitorRectangle(monitor, dpiX / BaseDpi);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// The left edge of the virtual screen in physical pixels (<c>GetSystemMetrics(SM_XVIRTUALSCREEN)</c> in the per-monitor context), or <c>null</c> when the call fails
    /// (the caller then parks the window at a coordinate that is off every screen). Zero is a valid answer: the primary monitor is the leftmost one.
    /// </summary>
    public static int? VirtualScreenLeftPx()
    {
        try
        {
            using var scope = PerMonitorDpiScope.Enter();
            return PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_XVIRTUALSCREEN);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException or InvalidOperationException)
        {
            return null;
        }
    }

    private static OskMonitor? MonitorRectangle(HMONITOR monitor, double scale)
    {
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (!PInvoke.GetMonitorInfo(monitor, ref info))
        {
            return null;
        }

        var rect = info.rcMonitor;
        return OskMonitor.FromPixels(rect.left, rect.top, rect.right, rect.bottom, scale);
    }
}
