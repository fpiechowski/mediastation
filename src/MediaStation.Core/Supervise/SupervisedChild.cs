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

    /// <summary>
    /// The name of the readiness event of the supervisor with this pid (AD-17: the objects of the pair are named by the pid of the
    /// supervisor). The supervisor creates it; the child opens it and sets it once, after the first snapshot of the home screen.
    /// </summary>
    public static string ReadyEventName(int supervisorPid) =>
        "Local\\MediaStation.Ready." + supervisorPid.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The name of the config-blocked event of the supervisor with this pid (AD-17, ticket 14.4, DW-376). The supervisor creates it; the child sets it once when its home screen
    /// comes with config errors, so the supervisor on probation knows at once that the start failed because of the config.
    /// </summary>
    public static string ConfigBlockedEventName(int supervisorPid) =>
        "Local\\MediaStation.ConfigBlocked." + supervisorPid.ToString(CultureInfo.InvariantCulture);

    /// <summary>The pid of the supervisor in the variable, or <c>null</c> when there is none (same rule as <see cref="IsSupervised"/>).</summary>
    public static int? SupervisorPid(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) && pid > 0 ? pid : null;

    /// <summary>True for a positive integer; anything else (missing, empty, text, 0, a sign or spaces) is not a supervisor.</summary>
    public static bool IsSupervised(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) && pid > 0;
}
