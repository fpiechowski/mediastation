using Windows.Win32;

namespace MediaStation.App.Platform.Window;

/// <summary>Adapter of <see cref="IWindowGhosting"/> on CsWin32 (AD-15): the one P/Invoke of the ghosting change.</summary>
internal sealed class Win32WindowGhosting : IWindowGhosting
{
    public void DisableForProcess() => PInvoke.DisableProcessWindowsGhosting();
}
