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
    /// How long a host waits for the app window: <c>startingTimeout − 2 s</c> and at most 20 s, and for a <c>startingTimeout</c> of 1–2 s half of it
    /// (DW-304), so the failure (<c>CommandFailed</c>) arrives before the <c>Starting</c> deadline and the tile enters <c>Failed</c> with a cause
    /// instead of <c>TimerElapsed</c> (ticket 10.4). The host counts it from the arrival of <c>StartApp</c>, so the process start and a previous
    /// session's stop are inside it. The margin covers only the work between the wait and the fact (the processes, the windows, the tree kill); slow
    /// file work comes after the fact (DW-305).
    /// </summary>
    public static TimeSpan Timeout(int startingTimeoutSeconds) =>
        TimeSpan.FromSeconds(startingTimeoutSeconds <= 2 ? startingTimeoutSeconds / 2.0 : Math.Min(startingTimeoutSeconds - 2, 20));
}

/// <summary>
/// The time a stop has before its deadline and the limits its stages take from it (DW-385): with a deadline shorter than the stages together,
/// each stage shrinks in proportion, so <c>ProcessExited</c> still comes before the deadline.
/// </summary>
internal static class HostStopBudget
{
    /// <summary>What a stop keeps of its deadline for the work no limit covers; at most half of the deadline.</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(2);

    /// <summary>The time left for the stages after <paramref name="elapsed"/> of <paramref name="deadline"/>; below zero once it is used up.</summary>
    public static TimeSpan Left(TimeSpan deadline, TimeSpan elapsed) =>
        deadline - TimeSpan.FromTicks(Math.Min(Margin.Ticks, deadline.Ticks / 2)) - elapsed;

    /// <summary>
    /// The limit of one stage: <paramref name="full"/> × min(1, <paramref name="left"/> / <paramref name="budget"/>), never below zero, where
    /// <paramref name="budget"/> is the sum of the full limits of the stages from this one on.
    /// </summary>
    public static TimeSpan Limit(TimeSpan full, TimeSpan budget, TimeSpan left) =>
        left >= budget ? full : left <= TimeSpan.Zero ? TimeSpan.Zero : full * (left / budget);
}

/// <summary>The names of the log entries of one process host that carry its prefix; literals of the host, so a search of the source finds them.</summary>
internal sealed record HostEntryNames(string ProbeFailed, string WatchFailed, string CommandFailed, string AdoptionSearchFailed);
