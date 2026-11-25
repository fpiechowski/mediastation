using System;

namespace MediaStation.Core.Orchestrator;

/// <summary>
/// When, after a start, the AudioRouter clears the mutes that an earlier instance left behind after a crash (AD-5, AD-14): at the end of the adoption window, because only then
/// is it known which trees (a browser and a Moonlight client that lived before the start) have a rule and stay muted. A pure decision with no clock.
/// </summary>
public static class StaleMuteCleanupPolicy
{
    /// <summary>The first check after <c>OrchestratorStarted</c>: the adoption probes get this long to answer.</summary>
    public static readonly TimeSpan FirstCheck = TimeSpan.FromSeconds(10);

    /// <summary>The recheck while an adoption or a leave is still going on.</summary>
    public static readonly TimeSpan Recheck = TimeSpan.FromSeconds(1);

    /// <summary>The ceiling: the command goes at the latest this long after the start, even while an adoption is still going on.</summary>
    public static readonly TimeSpan Latest = TimeSpan.FromSeconds(60);

    /// <summary>
    /// The fixed timer id. The <c>timerId</c> and <c>cmdId</c> numbers of the Orchestrator grow from 1, and this timer is one per process, so it has an id of its own, negative:
    /// the start of the loop does not shift the numbering of commands and timers that the other entries and tests rely on.
    /// </summary>
    public const long TimerId = -1;

    /// <summary>The owner of the deadline in <see cref="Contracts.ScheduleTimer"/>.</summary>
    public const string TimerOwner = "staleMuteCleanup";

    /// <summary>
    /// Whether the command goes now: nothing waits for an adopted page or for a leave, or <see cref="Latest"/> has passed since the start.
    /// </summary>
    public static bool ShouldClear(TimeSpan elapsed, bool anyAdoptionPending, bool anyLeavePending) =>
        elapsed >= Latest || (!anyAdoptionPending && !anyLeavePending);
}
