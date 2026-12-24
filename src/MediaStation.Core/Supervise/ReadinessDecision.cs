using System;

namespace MediaStation.Core.Supervise;

/// <summary>What the first home screen does to the writes in <c>config\</c> (AD-24, "Nieudany sygnał gotowości").</summary>
public enum WriteGate
{
    /// <summary>The signal reached the supervisor, or there is none: the writes open.</summary>
    Open,

    /// <summary>The signal failed, but no rollback can happen: the writes open at once.</summary>
    OpenWithoutSignal,

    /// <summary>The signal failed and a rollback can still happen, or nothing can exclude it: the writes stay closed until the process ends.</summary>
    Held,
}

/// <param name="HeldReason"><c>probation</c> or <c>probationUnreadable</c> with <see cref="WriteGate.Held"/>; <c>null</c> otherwise.</param>
public sealed record ReadinessDecision(WriteGate Gate, string? HeldReason = null)
{
    /// <summary>
    /// The table of AD-24. <paramref name="installedVersion"/> is the version folder of an installed exe, <c>null</c> without <c>install.json</c>.
    /// <paramref name="probation"/> is the read of the probation file; the caller reads it only after a failed signal of an installed exe.
    /// </summary>
    public static ReadinessDecision Resolve(bool signalled, string? installedVersion, ProbationRead probation)
    {
        ArgumentNullException.ThrowIfNull(probation);

        if (signalled)
        {
            return new ReadinessDecision(WriteGate.Open);
        }

        if (installedVersion is null)
        {
            return new ReadinessDecision(WriteGate.OpenWithoutSignal);
        }

        return probation switch
        {
            ProbationRead.Parsed parsed when string.Equals(parsed.Record.Version, installedVersion, StringComparison.OrdinalIgnoreCase) =>
                new ReadinessDecision(WriteGate.Held, "probation"),
            ProbationRead.Unreadable => new ReadinessDecision(WriteGate.Held, "probationUnreadable"),
            _ => new ReadinessDecision(WriteGate.OpenWithoutSignal),
        };
    }
}
