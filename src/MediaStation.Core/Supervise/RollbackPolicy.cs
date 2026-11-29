using System;

namespace MediaStation.Core.Supervise;

/// <summary>What <see cref="RollbackPolicy.OnFailedStart"/> decides.</summary>
public abstract record RollbackDecision
{
    private RollbackDecision()
    {
    }

    /// <summary>The start failed, but the limit is not reached: the backoff of <see cref="SupervisorBackoff"/> and a new start.</summary>
    public sealed record Restart : RollbackDecision;

    /// <summary>The limit is reached: go back to <paramref name="ToVersion"/> with the same handoff.</summary>
    public sealed record RollBack(string ToVersion, int FailedStarts) : RollbackDecision;
}

/// <summary>
/// The policy of the rollback (AD-17, ticket 11.12), in one place: a supervisor that was started with <c>--rollback-to</c> is on probation. Each start
/// of the child that ends without readiness counts as failed; the third in a row means go back (<see cref="FailedStartsLimit"/>). The first readiness of the
/// child ends the probation, and the backoff of ticket 11.11 rules from then on. A child that does not report readiness in
/// <see cref="ReadinessTimeout"/> fails too (<see cref="ReadinessDeadline"/>), so a version that hangs also goes back. Pure: the only clock is the injected
/// <see cref="TimeProvider"/>. No probation without a version to go back to or without an installation.
/// </summary>
public sealed class RollbackPolicy
{
    public const int FailedStartsLimit = 3;

    /// <summary>Switch failure reason: the task could not be pointed at the new exe.</summary>
    public const string TaskRepointFailed = "taskRepointFailed";

    /// <summary>Switch failure reason: the new supervisor could not be started.</summary>
    public const string StartFailed = "startFailed";

    /// <summary>Switch failure reason: the new supervisor ended before its readiness event.</summary>
    public const string NewSupervisorExited = "newSupervisorExited";

    /// <summary>Switch failure reason: the new supervisor gave no readiness event in time.</summary>
    public const string NewSupervisorTimeout = "newSupervisorTimeout";

    public static readonly TimeSpan ReadinessTimeout = TimeSpan.FromSeconds(120);

    private readonly string? _rollbackTo;
    private readonly TimeProvider _time;
    private bool _active;
    private int _failedStarts;

    /// <param name="rollbackTo">The value of <c>--rollback-to</c>; null or a name that is not a version folder name gives no probation.</param>
    /// <param name="installed">True when the supervisor has an installation (<c>install.json</c>).</param>
    /// <param name="failedStarts">The failed starts the probation begins with (from the probation file, ticket 14.3); cut to 0 and <see cref="FailedStartsLimit"/>.</param>
    public RollbackPolicy(string? rollbackTo, bool installed, TimeProvider time, int failedStarts = 0)
    {
        ArgumentNullException.ThrowIfNull(time);

        _time = time;
        _rollbackTo = rollbackTo;
        _active = installed && VersionFolder.IsValidName(rollbackTo);
        _failedStarts = Math.Clamp(failedStarts, 0, FailedStartsLimit);
    }

    /// <summary>The version the probation goes back to; <c>null</c> when the supervisor has none.</summary>
    public string? RollbackTo => _rollbackTo;

    /// <summary>True from the start of the supervisor until the first readiness (or a failed rollback).</summary>
    public bool IsActive => _active;

    public int FailedStarts => _failedStarts;

    /// <summary>The moment the child that starts now must be ready by, or <c>null</c> outside the probation (no limit there: there is nothing to go back to).</summary>
    public DateTimeOffset? ReadinessDeadline() => _active ? _time.GetUtcNow() + ReadinessTimeout : null;

    /// <summary>The child reported readiness: the probation ends. Returns the number of failed starts before it, or 0 when there was no probation.</summary>
    public int OnReady()
    {
        if (!_active)
        {
            return 0;
        }

        _active = false;
        return _failedStarts;
    }

    /// <summary>A start that failed: an end of the child without readiness, a start that threw, or a child killed after <see cref="ReadinessTimeout"/>.</summary>
    public RollbackDecision OnFailedStart()
    {
        if (!_active)
        {
            return new RollbackDecision.Restart();
        }

        // The count stops at the limit: after a transient failure of the rollback the probation goes on, and the next failed start tries the rollback again (AD-17, ticket 14.2).
        _failedStarts = Math.Min(_failedStarts + 1, FailedStartsLimit);
        return _failedStarts >= FailedStartsLimit
            ? new RollbackDecision.RollBack(_rollbackTo!, _failedStarts)
            : new RollbackDecision.Restart();
    }

    /// <summary>
    /// The reasons of a rollback that failed for a cause outside the plan (AD-17, ticket 14.2): the task could not be repointed, the new supervisor did not start,
    /// ended before its readiness event or gave none in time. The version to go back to may still be good.
    /// </summary>
    public static bool IsTransientFailure(string reason) =>
        reason is TaskRepointFailed or StartFailed or NewSupervisorExited or NewSupervisorTimeout;

    /// <summary>
    /// The rollback could not be done and the same version goes on under the backoff. A plan that was refused (<c>noExe</c>, <c>sameVersion</c>, <c>noTaskName</c>, ...) ends the probation.
    /// A transient failure (<see cref="IsTransientFailure"/>) keeps it, with the count at <see cref="FailedStartsLimit"/>, so the next failed start rolls back again.
    /// </summary>
    public void OnRollbackFailed(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);

        if (!IsTransientFailure(reason))
        {
            _active = false;
        }
    }
}
