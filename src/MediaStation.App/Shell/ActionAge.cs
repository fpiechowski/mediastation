namespace MediaStation.App.Shell;

/// <summary>
/// Freshness of an <see cref="Action"/> on its way to a UI consumer (AD-16, the shell bridge threshold): the one rule shared by <see cref="ShellOutbox"/>
/// and the on-screen keyboard panel (<see cref="OskPanelController"/>), so the two never drift apart. Pure: no clock of its own.
/// </summary>
public static class ActionAge
{
    /// <summary>The oldest an Action may be when it is delivered, in milliseconds.</summary>
    public const long MaxMs = 1000;

    /// <summary>
    /// Age modulo 2^32: <c>TsMono</c> may have a different number of "wraps" of the counter than the host clock (the hub starts with <c>high = 0</c>),
    /// and a 32-bit difference is immune to that. An age of 2^31 or more is an Action "from the future", not an old one.
    /// </summary>
    public static bool IsStale(long nowMs, long tsMono)
    {
        var age = unchecked((uint)(nowMs - tsMono));
        return age > MaxMs && age < 0x8000_0000;
    }
}
