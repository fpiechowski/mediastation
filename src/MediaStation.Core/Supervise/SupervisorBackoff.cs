using System;
using MediaStation.Core.Cli;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The restart policy of <c>--supervise</c> (AD-2): which exit codes are an intended end, and how long to wait after a
/// failure. A child that reported readiness (the first snapshot of the home screen, ticket 11.11) resets the sequence: its
/// failure is attempt 1. A child that failed before that, or a start that threw, is the previous attempt + 1. Pure: no clock.
/// </summary>
public sealed class SupervisorBackoff
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(1);

    public static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    private int _attempt;

    /// <summary>
    /// An exit code that ends the run on purpose: <c>Ok</c> 0, <c>InvalidArguments</c> 2, <c>AlreadyRunning</c> 3,
    /// <c>ConfigInvalid</c> 6 and <c>InstallInvalid</c> 10. Every other code (including -1 after a kill and the .NET
    /// unhandled-exception code) is a failure to restart from. That includes <c>CdpUnavailable</c> 12, <c>PortInUse</c> 13 and
    /// <c>ProfileInUse</c> 14: they are codes of <c>--smoke</c> only, the supervised child never returns them, so they are not
    /// an intended end (ticket 11.8, 2026-11-25 (auto)). <c>ApplyVersion</c> 15 is handled by the handoff before this decision;
    /// when the handoff fails the child is restarted like after any failure, and 16 is a code of <c>--apply-version</c> only.
    /// <c>RestartRequested</c> 19 is neither an end nor a failure: outside a probation <see cref="SupervisorRun"/> starts the child again at once, without this policy (AD-24).
    /// </summary>
    public static bool ShouldRestart(int exitCode) =>
        (ExitCode)exitCode is not (ExitCode.Ok or ExitCode.InvalidArguments or ExitCode.AlreadyRunning or ExitCode.ConfigInvalid or ExitCode.InstallInvalid);

    /// <summary>
    /// The wait before the next start after a failure, and which attempt of the sequence it is.
    /// <paramref name="childWasReady"/> is true when the child that just failed had reported readiness.
    /// </summary>
    public (TimeSpan Delay, int Attempt) Next(bool childWasReady)
    {
        if (childWasReady)
        {
            _attempt = 0;
        }

        if (_attempt < int.MaxValue)
        {
            _attempt++;
        }

        // 1 s * 2^(attempt - 1), capped; the exponent stops growing at the cap, so nothing overflows.
        var exponent = Math.Min(_attempt - 1, 5);
        var delay = TimeSpan.FromTicks(Math.Min(InitialDelay.Ticks << exponent, MaxDelay.Ticks));
        return (delay, _attempt);
    }
}
