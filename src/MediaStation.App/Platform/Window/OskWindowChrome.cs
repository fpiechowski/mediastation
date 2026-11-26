using System;
using System.Collections.Generic;
using System.Windows.Interop;
using MediaStation.Core.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Window;

/// <summary>
/// The Win32 side of the on-screen keyboard window (AD-9, AD-15; ticket 8.4): the extended style that keeps it from ever taking the foreground
/// (<c>WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW</c>, and <c>WS_EX_TOPMOST</c> from the WindowManager's first show), the <c>WM_MOUSEACTIVATE</c> answer <c>MA_NOACTIVATE</c>, the rounded corners of the
/// opaque window (a region) and the <c>oskWindowActivated</c> entry for every sign that the window was activated anyway: <c>WM_ACTIVATE</c> with an
/// activation, <c>WM_NCACTIVATE</c> with <c>TRUE</c> and <c>WM_SETFOCUS</c>. The entry is a <c>warn</c> with the message name only, never with text. Win32 stays in
/// <c>Platform/*</c>, so the window itself (<c>Shell/OskWindow</c>) holds no P/Invoke.
/// </summary>
internal sealed class OskWindowChrome : IDisposable
{
    /// <summary>Source of the keyboard log entries; the same as <c>WindowOskPort.Src</c> (a test pins the two together).</summary>
    public const string Src = "osk";

    /// <summary>The answer of <c>WM_MOUSEACTIVATE</c> that leaves the window and the foreground as they are.</summary>
    private const int MouseActivateNoActivate = 3;

    /// <summary>The <c>wParam</c> low word of <c>WM_ACTIVATE</c> for "the window was deactivated".</summary>
    private const int ActivateInactive = 0;

    private readonly HwndSource _source;
    private readonly ILog _log;
    private readonly HwndSourceHook _hook;
    private int _activations;

    public OskWindowChrome(HwndSource source, ILog log)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(log);

        _source = source;
        _log = log;
        _hook = OnMessage;
    }

    /// <summary>How many times the window reported an activation since the chrome was attached; the check wants zero (DW-222).</summary>
    public int Activations => _activations;

    /// <summary>
    /// Sets the extended style (<c>WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW</c>) and hooks the window procedure. Call once, when the handle exists and before the
    /// window is first shown. <c>WS_EX_TOPMOST</c> is not set here: <c>SetWindowLong</c> cannot make a window topmost, only <c>SetWindowPos(HWND_TOPMOST)</c> does,
    /// and that is the WindowManager's call at every show (<see cref="IWindowApi.ShowOskWindow"/>), which leaves the flag on the window.
    /// </summary>
    public void Attach()
    {
        var hwnd = new HWND(_source.Handle);
        // The extended style is 32 bits wide on every platform, so the plain (non-Ptr) calls are the right ones.
        var style = (uint)PInvoke.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        var wanted = style
            | (uint)WINDOW_EX_STYLE.WS_EX_NOACTIVATE
            | (uint)WINDOW_EX_STYLE.WS_EX_TOOLWINDOW;
        if (wanted != style)
        {
            PInvoke.SetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)wanted);
        }

        _source.AddHook(_hook);
    }

    /// <summary>
    /// Clips the window to a rounded rectangle of <paramref name="widthPx"/> × <paramref name="heightPx"/> device pixels with corners of
    /// <paramref name="radiusPx"/> (the window is opaque, so the corners are a region, not transparency; AD-9). The system owns the region after a successful call;
    /// a call it refused is logged and the region released (<see cref="OskWindowRegion"/>, DW-236).
    /// </summary>
    public void RoundCorners(int widthPx, int heightPx, int radiusPx)
    {
        var hwnd = new HWND(_source.Handle);
        OskWindowRegion.Apply(
            widthPx,
            heightPx,
            radiusPx,
            CreateRoundRegion,
            region => PInvoke.SetWindowRgn(hwnd, new HRGN(region), true) != 0,
            region => PInvoke.DeleteObject(new HGDIOBJ(region)),
            _log);
    }

    /// <summary>The handle of <c>CreateRoundRectRgn</c> as a plain integer (0 when the system could not create the region), for <see cref="OskWindowRegion"/>.</summary>
    private static unsafe nint CreateRoundRegion(int left, int top, int right, int bottom, int ellipseWidth, int ellipseHeight) =>
        (nint)PInvoke.CreateRoundRectRgn(left, top, right, bottom, ellipseWidth, ellipseHeight).Value;

    public void Dispose() => _source.RemoveHook(_hook);

    private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch ((uint)msg)
        {
            case PInvoke.WM_MOUSEACTIVATE:
                // A click on the panel must not activate it (AD-9); the pointer is ticket 8.6's business.
                handled = true;
                return MouseActivateNoActivate;
            case PInvoke.WM_ACTIVATE when (wParam.ToInt64() & 0xFFFF) != ActivateInactive:
                Report("WM_ACTIVATE");
                break;
            case PInvoke.WM_NCACTIVATE when wParam != IntPtr.Zero:
                Report("WM_NCACTIVATE");
                break;
            case PInvoke.WM_SETFOCUS:
                Report("WM_SETFOCUS");
                break;
        }

        return IntPtr.Zero;
    }

    private void Report(string message)
    {
        _activations++;
        _log.Warn(Src, "oskWindowActivated", new Dictionary<string, object?> { ["message"] = message });
    }
}
