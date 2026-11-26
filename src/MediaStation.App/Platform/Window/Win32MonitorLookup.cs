using System;
using System.Runtime.InteropServices;
using MediaStation.App.Shell;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The monitor of a window and its scale, in the space where the keyboard window is placed (AD-9, AD-2, ticket 11.16, DW-236). App is <c>SYSTEM_AWARE</c>, so the
/// <c>Left</c> and <c>Top</c> of a WPF window are DIPs of the system DPI; <c>GetMonitorInfo</c> on the UI thread, without changing the DPI context of the thread, returns
/// <c>rcMonitor</c> in the same virtualized space as <c>GetDpiForWindow</c> of the shell window (the system DPI), so <c>rcMonitor</c> divided by <c>GetDpiForWindow / 96</c> is the
/// monitor in DIPs. The scale comes from the window that stands on the monitor, not from the keyboard window, which is parked off every screen when it is placed.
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

            var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
            if (!PInvoke.GetMonitorInfo(monitor, ref info))
            {
                return null;
            }

            var rect = info.rcMonitor;
            return OskMonitor.FromPixels(rect.left, rect.top, rect.right, rect.bottom, dpi / BaseDpi);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException or InvalidOperationException)
        {
            return null;
        }
    }
}
