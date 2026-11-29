using System.ComponentModel;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;
using Microsoft.Win32;
using Windows.Win32;

namespace MediaStation.App.Platform.System;

/// <summary>The platform side of <see cref="SessionEndSignalSource"/>: the shutdown order of the process and the events of the end of the Windows session.</summary>
internal interface ISessionEndPlatform
{
    /// <summary>Sets the position of the process in the shutdown order (<c>SetProcessShutdownParameters</c>).</summary>
    /// <exception cref="Win32Exception">The call returned <c>FALSE</c>.</exception>
    void SetShutdownOrder(uint level, uint flags);

    /// <summary>Reads the position back (<c>GetProcessShutdownParameters</c>).</summary>
    /// <exception cref="Win32Exception">The call returned <c>FALSE</c>.</exception>
    (uint Level, uint Flags) GetShutdownOrder();

    /// <summary>Calls <paramref name="signal"/> for every end of the session, on the thread of the system event; the handler never cancels the end. Disposing the result unsubscribes.</summary>
    IDisposable Subscribe(global::System.Action<SessionEndReason> signal);
}

/// <summary>
/// The real <see cref="ISessionEndSignal"/> of the supervisor (AD-17, "Koniec sesji Windows", ticket 14.14, DW-328). It subscribes to <c>SystemEvents.SessionEnding</c> and <c>SessionEnded</c>
/// first, then sets the position of the supervisor in the shutdown order to <c>0x3FF</c> with <c>SHUTDOWN_NORETRY</c>: Windows then asks the supervisor about the end of the session before it asks the child
/// (<c>0x280</c>), so the signal is set before the child ends. The handler only stores the value in a <see cref="SessionEndLatch"/>: no log, no I/O, no wait, and it never sets <c>Cancel</c>.
/// The class never throws: a part that fails is an entry in the log and the other part works on.
/// </summary>
internal sealed class SessionEndSignalSource : ISessionEndSignal, IDisposable
{
    /// <summary>The level of the process in the shutdown order: above the default level of the child (<c>0x280</c>), so Windows notifies the supervisor first.</summary>
    internal const uint ShutdownLevel = 0x3FF;

    /// <summary>Windows does not show a retry dialog for the process (<c>SHUTDOWN_NORETRY</c>).</summary>
    internal const uint ShutdownNoRetry = 0x1;

    private readonly SessionEndLatch _latch = new();
    private IDisposable? _subscription;

    /// <summary>The source on the real platform.</summary>
    public static SessionEndSignalSource Start(ILog log) => new(log, new SystemSessionEndPlatform());

    /// <summary>The seam of the tests: the same steps on a fake platform.</summary>
    internal SessionEndSignalSource(ILog log, ISessionEndPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(platform);

        try
        {
            _subscription = platform.Subscribe(reason => _latch.TrySet(reason));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Warn(SupervisorRun.Src, "superviseSessionEndUnavailable", new Dictionary<string, object?> { ["error"] = ex.GetType().Name }, ex);
        }

        try
        {
            platform.SetShutdownOrder(ShutdownLevel, ShutdownNoRetry);
            var (level, flags) = platform.GetShutdownOrder();
            log.Info(SupervisorRun.Src, "superviseShutdownOrder", new Dictionary<string, object?> { ["level"] = (int)level, ["flags"] = (int)flags });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.Warn(
                SupervisorRun.Src,
                "superviseShutdownOrderFailed",
                new Dictionary<string, object?> { ["win32Error"] = (ex as Win32Exception)?.NativeErrorCode },
                ex);
        }
    }

    /// <inheritdoc />
    public SessionEndReason? Reason => _latch.Reason;

    /// <summary>Unsubscribes from the system events. The shutdown order stays: the process is ending.</summary>
    public void Dispose()
    {
        _subscription?.Dispose();
        _subscription = null;
    }
}

/// <summary>The real platform: CsWin32 for the shutdown order, <c>SystemEvents</c> for the events (the pattern of <c>SystemEventsDisplayChangeSource</c>).</summary>
internal sealed class SystemSessionEndPlatform : ISessionEndPlatform
{
    /// <inheritdoc />
    public void SetShutdownOrder(uint level, uint flags)
    {
        if (!PInvoke.SetProcessShutdownParameters(level, flags))
        {
            throw new Win32Exception();
        }
    }

    /// <inheritdoc />
    public (uint Level, uint Flags) GetShutdownOrder()
    {
        if (!PInvoke.GetProcessShutdownParameters(out var level, out var flags))
        {
            throw new Win32Exception();
        }

        return (level, flags);
    }

    /// <inheritdoc />
    public IDisposable Subscribe(global::System.Action<SessionEndReason> signal)
    {
        ArgumentNullException.ThrowIfNull(signal);

        SessionEndingEventHandler ending = (_, e) => signal(Map(e.Reason));
        SessionEndedEventHandler ended = (_, e) => signal(Map(e.Reason));
        SystemEvents.SessionEnding += ending;
        SystemEvents.SessionEnded += ended;
        return new Subscription(() =>
        {
            SystemEvents.SessionEnding -= ending;
            SystemEvents.SessionEnded -= ended;
        });
    }

    /// <summary><c>Logoff</c> is a logoff; every other reason (<c>SystemShutdown</c>, a restart as well) is a shutdown.</summary>
    internal static SessionEndReason Map(SessionEndReasons reason) =>
        reason == SessionEndReasons.Logoff ? SessionEndReason.Logoff : SessionEndReason.Shutdown;

    private sealed class Subscription(global::System.Action unsubscribe) : IDisposable
    {
        private global::System.Action? _unsubscribe = unsubscribe;

        public void Dispose() => Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
    }
}
