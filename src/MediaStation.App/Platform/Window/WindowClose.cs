using Windows.Win32;
using Windows.Win32.Foundation;

namespace MediaStation.App.Platform.Window;

/// <summary>Asks a top-level window to close the way its own close button does (<c>WM_CLOSE</c>), without touching its process.</summary>
internal static class WindowClose
{
    private const uint WmClose = 0x0010;

    /// <summary>Posts <c>WM_CLOSE</c> to <paramref name="hwnd"/>; <c>false</c> when the window is gone or the post failed. Never throws.</summary>
    public static bool Post(long hwnd)
    {
        try
        {
            return PInvoke.PostMessage(new HWND((nint)hwnd), WmClose, default, default);
        }
        catch (global::System.Exception ex) when (ex is not global::System.OutOfMemoryException)
        {
            return false;
        }
    }
}
