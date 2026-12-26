using Windows.Win32;

namespace MediaStation.App.Platform.Window;

/// <summary>The Windows desktop: the process that shows the desktop and the taskbar (ticket 2.11).</summary>
internal static class DesktopShell
{
    /// <summary>The pid of the owner of the shell window; <c>null</c> when Windows has no shell window (for example right after the sign-in).</summary>
    public static unsafe int? ProcessId()
    {
        var window = PInvoke.GetShellWindow();
        if (window.IsNull)
        {
            return null;
        }

        uint pid;
        return PInvoke.GetWindowThreadProcessId(window, &pid) == 0 || pid == 0 ? null : (int)pid;
    }
}
