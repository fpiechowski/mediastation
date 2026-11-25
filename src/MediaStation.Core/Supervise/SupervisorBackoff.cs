using System;
using MediaStation.Core.Cli;

namespace MediaStation.Core.Supervise;

/// <summary>
/// The restart policy of <c>--supervise</c> (AD-2): which exit codes are an intended end, and how long to wait after a
/// failure. A child that lived at least <see cref="StableAfter"/> resets the sequence (the next failure is attempt 1).
/// Pure: the clock is a <see cref="TimeProvider"/>. Entry 11 (readiness) replaces "lived long enough" with a real signal.
/// </summary>
public sealed class SupervisorBackoff(TimeProvider time)
{
    public static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(1);

    public static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan StableAfter = TimeSpan.FromSeconds(60);

    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private long _startedAt;
    private int _attempt;

    /// <summary>
    /// An exit code that ends the run on purpose: <c>Ok</c> 0, <c>InvalidArguments</c> 2, <c>AlreadyRunning</c> 3,
    /// <c>ConfigInvalid</c> 6 and <c>InstallInvalid</c> 10. Every other code (including -1 after a kill and the .NET
    /// unhandled-exception code) is a failure to restart from. That includes <c>CdpUnavailable</c> 12, <c>PortInUse</c> 13 and
    /// <c>ProfileInUse</c> 14: they are codes of <c>--smoke</c> only, the supervised child never returns them, so they are not
    /// an intended end (ticket 11.8, 2026-11-25 (auto)).
    /// </summary>
    public static bool ShouldRestart(int exitCode) =>
        (ExitCode)exitCode is not (ExitCode.Ok or ExitCode.InvalidArguments or ExitCode.AlreadyRunning or ExitCode.ConfigInvalid or ExitCode.InstallInvalid);

    /// <summary>Marks the moment a start is attempted; the child's life time is counted from it.</summary>
    public void RecordStart() => _startedAt = _time.GetTimestamp();

    /// <summary>The wait before the next start after a failure, and which attempt of the sequence it is.</summary>
    public (TimeSpan Delay, int Attempt) Next()
    {
        if (_time.GetElapsedTime(_startedAt) >= StableAfter)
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
