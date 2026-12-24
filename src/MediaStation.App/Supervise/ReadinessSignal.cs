using System;
using System.Collections.Generic;
using System.Threading;
using MediaStation.Core.Logging;
using MediaStation.Core.Supervise;

namespace MediaStation.App.Supervise;

/// <summary>
/// The readiness signal of the supervised child (AD-17, ticket 11.11): a one-shot latch. <see cref="Signal"/> opens the named event of the
/// supervisor (<see cref="SupervisedChild.ReadyEventName"/>) and sets it, once. A child that runs without a supervisor does nothing and
/// writes nothing. A supervisor whose event cannot be opened is a <c>readySignalFailed</c> warning, and the child goes on (the supervisor then
/// treats a failure of this child as one before readiness). <see cref="SignalConfigBlocked"/> does the same for the config-blocked event of ticket 14.4 (<see cref="SupervisedChild.ConfigBlockedEventName"/>),
/// with a latch of its own.
/// <see cref="Signal"/> says whether the start counts as ready: <c>true</c> when the event is set or there is no supervisor. App writes nothing in <c>config\\</c> without it (AD-24).
/// </summary>
public sealed class ReadinessSignal
{
    public const string Src = "app";

    private readonly int? _supervisorPid;
    private readonly Func<string, EventWaitHandle?> _open;
    private readonly ILog _log;
    private int _signaled;
    private bool _ready;
    private int _configBlockedSignaled;

    /// <param name="supervisorPid">The pid from <c>MEDIASTATION_SUPERVISOR_PID</c>; <c>null</c> without a supervisor.</param>
    /// <param name="open">Opens an existing named event; <c>null</c> when there is none. In the app: <see cref="OpenNamedEvent"/>.</param>
    public ReadinessSignal(int? supervisorPid, Func<string, EventWaitHandle?> open, ILog log)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(log);

        _supervisorPid = supervisorPid;
        _open = open;
        _log = log;
    }

    public static EventWaitHandle? OpenNamedEvent(string name) =>
        EventWaitHandle.TryOpenExisting(name, out var handle) ? handle : null;

    /// <summary>Sets the event of the supervisor the first time it is called; every later call does nothing.</summary>
    public bool Signal()
    {
        if (_supervisorPid is null)
        {
            return true;
        }

        if (SetOnce(ref _signaled, SupervisedChild.ReadyEventName, "readySignaled", "readySignalFailed") is { } set)
        {
            _ready = set;
        }

        return _ready;
    }

    /// <summary>
    /// Sets the config-blocked event of the supervisor the first time it is called (AD-17, ticket 14.4, DW-376): the home screen came with config errors. The supervisor on probation then
    /// fails the start at once. Every later call does nothing; a child without a supervisor does nothing.
    /// </summary>
    public void SignalConfigBlocked() =>
        SetOnce(ref _configBlockedSignaled, SupervisedChild.ConfigBlockedEventName, "configBlockedSignaled", "configBlockedSignalFailed");

    // null = this call did not try: there is no supervisor or the latch is taken.
    private bool? SetOnce(ref int latch, Func<int, string> eventName, string signaled, string failed)
    {
        if (_supervisorPid is not { } pid || Interlocked.Exchange(ref latch, 1) != 0)
        {
            return null;
        }

        try
        {
            using var handle = _open(eventName(pid));
            if (handle is null)
            {
                _log.Warn(Src, failed, new Dictionary<string, object?> { ["supervisorPid"] = pid, ["reason"] = "eventNotFound" });
                return false;
            }

            handle.Set();
            _log.Info(Src, signaled, new Dictionary<string, object?> { ["supervisorPid"] = pid });
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Warn(Src, failed, new Dictionary<string, object?> { ["supervisorPid"] = pid, ["reason"] = ex.Message }, ex);
            return false;
        }
    }
}
