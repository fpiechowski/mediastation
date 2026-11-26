using MediaStation.Core.Input;

namespace MediaStation.App.Platform.Input;

/// <summary>
/// The foreground probe of a caller that has none (the input calibration, tests): the foreground window is always ours, so nothing is released for a foreign
/// window. It is the explicit form of "no probe", so <see cref="PointerInput"/> can require a probe and never carry a <c>null</c> (DW-244).
/// </summary>
internal sealed class AlwaysManagedForeground : IForegroundProbe
{
    /// <summary>The one instance; the probe has no state.</summary>
    internal static readonly AlwaysManagedForeground Instance = new();

    private AlwaysManagedForeground()
    {
    }

    /// <inheritdoc />
    public bool IsManaged() => true;
}
