using System.Threading;

namespace MediaStation.Core.Supervise;

/// <summary>Why the Windows session ends (AD-17, "Koniec sesji Windows", ticket 14.14, DW-328).</summary>
public enum SessionEndReason
{
    /// <summary>The user logs off.</summary>
    Logoff,

    /// <summary>Windows shuts down or restarts.</summary>
    Shutdown,
}

/// <summary>
/// The signal that the Windows session is ending (AD-17, ticket 14.14). It is a latch: after the first signal the value does not change.
/// The adapter in App fills it from <c>SystemEvents.SessionEnding</c> and <c>SessionEnded</c>; a test fills it at any moment of a run.
/// </summary>
public interface ISessionEndSignal
{
    /// <summary>The reason of the first signal, or <c>null</c> as long as no signal came.</summary>
    SessionEndReason? Reason { get; }
}

/// <summary>
/// The latch of <see cref="ISessionEndSignal"/>: the first <see cref="TrySet"/> wins. It only stores a value, so a handler of a system event can call it
/// without a log, I/O or a wait.
/// </summary>
public sealed class SessionEndLatch : ISessionEndSignal
{
    // 0 means no signal; a signal is stored as the value of the reason plus one.
    private int _state;

    /// <inheritdoc />
    public SessionEndReason? Reason => Volatile.Read(ref _state) is var state and > 0 ? (SessionEndReason)(state - 1) : null;

    /// <summary>Stores the reason when no signal came before.</summary>
    /// <returns><c>true</c> when this call stored the reason; <c>false</c> when the latch already held one.</returns>
    public bool TrySet(SessionEndReason reason) => Interlocked.CompareExchange(ref _state, (int)reason + 1, 0) == 0;
}
