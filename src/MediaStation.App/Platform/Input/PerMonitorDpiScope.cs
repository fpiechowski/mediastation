using System;
using Windows.Win32;
using Windows.Win32.UI.HiDpi;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// Sets the calling thread to <c>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2</c> for the length of a scope and restores the previous context on
/// <see cref="Dispose"/> (AD-8, "Przestrzeń współrzędnych"). App is PerMonitorV2 through its manifest (AD-2), so the process already has this context. The scope
/// stays as the explicit guarantee of the coordinate space, not as a workaround: <c>GetWindowRect</c>, <c>GetClipCursor</c>, <c>ClipCursor</c> and the other calls
/// with coordinates are in the physical pixels <c>MSLLHOOKSTRUCT.pt</c> is in, whatever context the calling thread got. The window procedure of a window switches
/// the thread to the context of its creation, and a window created in another context cannot change the space of the hook, so the scope is set around every
/// call, not once per thread.
/// </summary>
internal readonly ref struct PerMonitorDpiScope
{
    private readonly DPI_AWARENESS_CONTEXT _previous;
    private readonly bool _set;

    /// <summary><c>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2</c> is the pseudo-handle <c>-4</c> of the Win32 API.</summary>
    private const nint PerMonitorAwareV2 = -4;

    private PerMonitorDpiScope(DPI_AWARENESS_CONTEXT previous)
    {
        _previous = previous;
        _set = !previous.IsNull;
    }

    /// <summary>
    /// Enters the context; a failure of the call, or a Windows older than 10 1703 (build 15063, no per-monitor v2), leaves the thread as it was and
    /// <see cref="Dispose"/> does nothing.
    /// </summary>
    internal static PerMonitorDpiScope Enter() =>
        OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063)
            ? new(PInvoke.SetThreadDpiAwarenessContext(new DPI_AWARENESS_CONTEXT(PerMonitorAwareV2)))
            : default;

    public void Dispose()
    {
        if (_set && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 15063))
        {
            PInvoke.SetThreadDpiAwarenessContext(_previous);
        }
    }
}
