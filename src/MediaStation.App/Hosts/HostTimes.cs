using System;

namespace MediaStation.App.Hosts;

/// <summary>The time constants shared by the process hosts (DW-319).</summary>
internal static class HostTimes
{
    /// <summary>How long the root gets to exit after <c>WM_CLOSE</c> before the tree is killed.</summary>
    public static readonly TimeSpan GracefulClose = TimeSpan.FromSeconds(5);

    /// <summary>How long the host waits for the root to exit after the tree kill.</summary>
    public static readonly TimeSpan KillExit = TimeSpan.FromSeconds(5);

    /// <summary>The interval of the window search.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);
}

/// <summary>The wait for the window of a started process (ticket 10.4, ticket 11.20).</summary>
internal static class HostWindow
{
    /// <summary>
    /// How long a host waits for the app window: <c>startingTimeout − 2 s</c> clamped to 1–20 s, so the failure (<c>CommandFailed</c>) arrives
    /// before the <c>Starting</c> deadline and the tile enters <c>Failed</c> with a cause instead of <c>TimerElapsed</c> (ticket 10.4). The host counts
    /// it from the arrival of <c>StartApp</c>, so the process start and a previous session's stop are inside it; the 2 s margin covers only the work
    /// after the wait (diagnostics, tree kill) and is not measured. With <c>startingTimeout</c> of 1–2 s the 1 s floor reaches the deadline, and
    /// <c>TimerElapsed</c> may win.
    /// </summary>
    public static TimeSpan Timeout(int startingTimeoutSeconds) =>
        TimeSpan.FromSeconds(Math.Clamp(startingTimeoutSeconds - 2, 1, 20));
}

/// <summary>The names of the log entries of one process host that carry its prefix; literals of the host, so a search of the source finds them.</summary>
internal sealed record HostEntryNames(string ProbeFailed, string WatchFailed, string CommandFailed, string AdoptionSearchFailed);
