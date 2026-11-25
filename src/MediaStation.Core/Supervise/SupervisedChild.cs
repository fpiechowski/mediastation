using System.Globalization;

namespace MediaStation.Core.Supervise;

/// <summary>
/// How a child knows it runs under a supervisor (AD-2): the supervisor sets <see cref="EnvironmentVariable"/> to its own
/// pid. The child gets no argument (it must never become a supervisor), so the environment is the only channel. Under a
/// supervisor nothing may block on a dialog; the supervisor restarts the child instead.
/// </summary>
public static class SupervisedChild
{
    public const string EnvironmentVariable = "MEDIASTATION_SUPERVISOR_PID";

    /// <summary>True for a positive integer; anything else (missing, empty, text, 0, a sign or spaces) is not a supervisor.</summary>
    public static bool IsSupervised(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) && pid > 0;
}
