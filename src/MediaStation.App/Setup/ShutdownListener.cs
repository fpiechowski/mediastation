using System;
using System.Threading;
using MediaStation.Core.Logging;

namespace MediaStation.App.Setup;

/// <summary>
/// The app side of the shutdown event (AD-32): a named manual-reset event that <c>--shutdown</c> sets. The running app waits for it and then ends
/// in the regular way, with code 0, also when no supervisor runs.
/// </summary>
internal sealed class ShutdownListener : IDisposable
{
    private readonly EventWaitHandle _event;
    private readonly RegisteredWaitHandle _wait;

    /// <param name="eventName">The name of the event (<see cref="MediaStation.Core.Install.InstallDefaults.ShutdownEventName"/> in the product).</param>
    /// <param name="shutdown">Ends the app; it runs once, on a thread of the pool.</param>
    /// <param name="log">The log of the app.</param>
    public ShutdownListener(string eventName, System.Action shutdown, ILog log)
    {
        ArgumentException.ThrowIfNullOrEmpty(eventName);
        ArgumentNullException.ThrowIfNull(shutdown);
        ArgumentNullException.ThrowIfNull(log);

        _event = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, eventName);
        _wait = ThreadPool.RegisterWaitForSingleObject(
            _event,
            (_, _) =>
            {
                log.Info("app", "shutdownRequested");
                shutdown();
            },
            state: null,
            Timeout.Infinite,
            executeOnlyOnce: true);
    }

    public void Dispose()
    {
        _wait.Unregister(null);
        _event.Dispose();
    }
}
