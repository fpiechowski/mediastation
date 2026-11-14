using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The gate of the <c>foreground</c> text route (AD-9, DW-221): is the window in the foreground the target of the keyboard. Both windows are reduced to their
/// <c>GA_ROOT</c> before the comparison, so a child window of the target (the text control the handle may name) matches a foreground window that is its
/// top-level parent. Only the child/parent chain is resolved: <c>GA_ROOT</c> does not follow owners, so an owned window of the target (a dialog) counts as a
/// different window, which is the safe direction (nothing is typed). No foreground window (secure desktop, an Alt+Tab switcher, a window being destroyed) is
/// "not the target". It makes a few cheap calls and blocks nothing, so the text sink can call it right before every <c>SendInput</c>, on the thread that sends.
/// </summary>
internal static class Win32ForegroundTarget
{
    /// <summary>Whether the root of the foreground window is the root of <paramref name="hwnd"/>.</summary>
    /// <param name="hwnd">Handle of the target window (<c>OskTarget.Hwnd</c>).</param>
    public static unsafe bool IsForeground(long hwnd)
    {
        if (hwnd == 0)
        {
            return false;
        }

        var foreground = PInvoke.GetForegroundWindow();
        if (foreground.IsNull)
        {
            return false;
        }

        var target = new Windows.Win32.Foundation.HWND((nint)hwnd);
        if (!PInvoke.IsWindow(target))
        {
            return false;
        }

        return Root(foreground) == Root(target);
    }

    private static unsafe nint Root(Windows.Win32.Foundation.HWND window)
    {
        var root = PInvoke.GetAncestor(window, GET_ANCESTOR_FLAGS.GA_ROOT);
        return (nint)(root.IsNull ? window.Value : root.Value);
    }
}
