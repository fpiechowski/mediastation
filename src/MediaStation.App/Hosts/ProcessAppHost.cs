using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts;

/// <summary>
/// The shared base of the hosts that run an app as a process with a window (<c>NativeAppHost</c>, <c>MoonlightHost</c>; DW-319, ticket 11.20): the
/// session map and its gate, the registration of a started or adopted session, the stop, the exit watcher, the adoption of a live process (the
/// search of the host decides which process; this class opens it, finds its window and registers it), the wait for the window that counts from the
/// arrival of <see cref="StartApp"/> and ends with one last search, and the silent commands of an app without a page. A host keeps what differs:
/// the start of its own process, the search of a live process and, for Moonlight, the <c>quit</c> stage of a stop.
/// <para>
/// DW-58: the decision, the <see cref="HostSession.ExitReported"/> flag, the deregistration and <see cref="ProcessExited"/> are one section under the gate;
/// <see cref="ProcessExited"/> goes out at most once per process, and the previous session of a restart is marked <see cref="HostSession.Stopping"/> in the
/// section that removes it, by a restart and by a stop. The posts under the lock only enqueue to the Orchestrator loop.
/// </para>
/// <para>
/// DW-320, DW-607: the fact of a window goes out in one section under the gate (<see cref="TryPostWindow"/>), which checks that the session is still the
/// app's, is not stopping and has no reported exit. DW-385: the stages of a stop take their limits from what is left of <c>stoppingTimeout</c>
/// (<see cref="HostStopBudget"/>). DW-391: the process object of a rejected adoption candidate is disposed; the one of a live session stays with its watcher.
/// </para>
/// <para>
/// Ticket 2.12 (AD-10): the host reports the end of a program only when the process of its session has ended. A stop whose process is still alive, or
/// whose state Windows does not give, fails with <see cref="CommandFailed"/>, and the host keeps the session (<see cref="Retain"/>): a second stop kills
/// the same tree, a start runs no second process, and a later end of the process gives <see cref="ProcessExited"/>.
/// </para>
/// </summary>
internal abstract class ProcessAppHost<TSession> : IAppHostPort
    where TSession : HostSession
{
    /// <summary>Source of the log entries of the process hosts.</summary>
    protected const string HostSource = "host";

    protected readonly ILog _log;
    protected readonly Action<IOrchestratorMessage> _post;
    protected readonly IWindowApi _windows;
    protected readonly Func<IReadOnlyList<KeyValuePair<int, int>>> _processParents;
    protected readonly Func<int, IHostProcess?> _openProcess;
    protected readonly Func<long, bool> _postClose;
    protected readonly TimeProvider _time;
    protected readonly TimeSpan _windowTimeout;
    protected readonly TimeSpan _stoppingTimeout;

    private readonly HostEntryNames _names;
    private readonly object _gate = new();
    private readonly Dictionary<string, TSession> _sessions = new(StringComparer.Ordinal);

    /// <summary>Apps whose exit the watcher reported and that got neither a Stop nor a new session since; under <see cref="_gate"/>.</summary>
    private readonly HashSet<string> _exitsReported = new(StringComparer.Ordinal);

    protected ProcessAppHost(
        ILog log,
        Action<IOrchestratorMessage> post,
        IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processParents,
        Func<int, IHostProcess?> openProcess,
        Func<long, bool> postClose,
        TimeProvider time,
        TimeSpan windowTimeout,
        TimeSpan stoppingTimeout,
        HostEntryNames names)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(processParents);
        ArgumentNullException.ThrowIfNull(openProcess);
        ArgumentNullException.ThrowIfNull(postClose);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(windowTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(stoppingTimeout, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(names);

        _log = log;
        _post = post;
        _windows = windows;
        _processParents = processParents;
        _openProcess = openProcess;
        _postClose = postClose;
        _time = time;
        _windowTimeout = windowTimeout;
        _stoppingTimeout = stoppingTimeout;
        _names = names;
    }

    /// <summary>The window class the host looks for in the process tree; <c>null</c> takes the main window of any class.</summary>
    protected abstract string? WindowClass { get; }

    /// <summary>The start of the app on a background task; <paramref name="received"/> is the clock reading at the arrival of the command.</summary>
    protected abstract Task StartCoreAsync(StartApp command, long received);

    /// <summary>The probe of an app that has no session here: adopts a live process or stays silent. Runs on a background task; an exception is logged by the base.</summary>
    protected abstract void ProbeCore(ProbeExisting command);

    /// <summary>
    /// The stop of a session that <c>Stop</c> took out of the map and marked as stopping: the host closes the process and returns the fields of the
    /// <c>appStopped</c> entry that follow <c>appId</c> and <c>cmdId</c> (of the <c>appStopFailed</c> entry when the process survived).
    /// <paramref name="left"/> gives the time left for the stages at the moment it is called (<see cref="HostStopBudget.Left"/>).
    /// </summary>
    protected abstract Task<IReadOnlyDictionary<string, object?>> StopSessionAsync(TSession session, StopApp command, Func<TimeSpan> left);

    /// <summary>The failure of a start that a Stop or a newer start ended: the host's entry with the reason <c>stoppedDuringStart</c>, then the fact.</summary>
    protected abstract void FailStoppedStart(StartApp command);

    /// <summary>Takes the entries of this host from the registry (AD-25).</summary>
    public abstract void SetRegistry(SetAppRegistry command);

    /// <summary>Starts the app and waits for its window in the background; the result comes back as an Event with the same <c>cmdId</c>.</summary>
    public void Start(StartApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The window timeout counts from here, where the command arrives, not from the process start: the thread-pool dispatch, the stop of
        // a previous session and Process.Start come out of the same budget as the Starting deadline (ticket 10.4 review, ticket 11.20).
        var received = _time.GetTimestamp();
        try
        {
            _ = Task.Run(() => StartCoreAsync(command, received));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Closes the app in the background and confirms with <see cref="CommandCompleted"/>, preceded by <see cref="ProcessExited"/> unless the watcher
    /// reported that exit already; no session is success too (nothing to close). A program that survives the stop gives only <see cref="CommandFailed"/>.
    /// </summary>
    public void Stop(StopApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The Stopping deadline counts from here, where the command arrives (DW-385).
        var received = _time.GetTimestamp();
        try
        {
            _ = Task.Run(() => StopCoreAsync(command, received));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Re-reports the window of the own live session; without a session the host adopts a live process of the entry and stays silent when there is
    /// none. The search is slow, so it runs off the Orchestrator loop.
    /// </summary>
    public void Probe(ProbeExisting command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => ProbeSafe(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogProbeFailed(command, ex);
        }
    }

    /// <summary>An app without a session to renew: silence is the right answer.</summary>
    public void Renew(RenewSession command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>An app without a page; the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendAction(SendPageAction command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>An app without a page; the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendBack(SendPageBack command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>An app without a browser history; the Orchestrator sends this command to `website` apps only.</summary>
    public void NavigateBack(NavigateBack command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A host without games; the Moonlight host runs <c>quit</c> (AD-30).</summary>
    public virtual void QuitGame(QuitGame command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>An app without a page; the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendPause(SendPagePause command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>An app without a page: it stays silent like <see cref="Renew"/>, and <see cref="StopApp"/> gets its deadline in the Orchestrator.</summary>
    public void SendPrepareClose(SendPagePrepareClose command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>An app without a page; the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendOsk(SendPageOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Stage that ended the process: <c>quit</c>, <c>close</c> (<c>WM_CLOSE</c>), <c>kill</c> (tree kill) or <c>none</c> (no process).</summary>
    protected readonly record struct StopOutcome(bool Graceful, string Stage);

    /// <summary>The window of the app <paramref name="appId"/> in the process tree of <paramref name="rootPid"/>, chosen by <see cref="PickWindow"/>.</summary>
    protected WindowInfo? FindWindow(string appId, int rootPid) =>
        PickWindow(appId, _windows.EnumerateTopLevel(), WindowTreePicker.Descendants(rootPid, _processParents()));

    /// <summary>
    /// The window of the app <paramref name="appId"/> among <paramref name="windows"/> whose process is in <paramref name="tree"/>; <c>null</c> while there is none.
    /// The default is the main window of the class <see cref="WindowClass"/> (<see cref="WindowTreePicker.Pick"/>). A host overrides it when the window depends on the entry
    /// (Moonlight in app mode, AD-15); every search of the base goes through it.
    /// </summary>
    protected virtual WindowInfo? PickWindow(string appId, IEnumerable<WindowInfo> windows, ISet<int> tree) =>
        WindowTreePicker.Pick(windows, tree, WindowClass);

    /// <summary>
    /// The handle that <c>WM_CLOSE</c> goes to when the session is closed (<see cref="CloseAndKillAsync"/>); the default is the attached window.
    /// A host overrides it when the attached window is not the one that closes the app (Moonlight in app mode: the Qt main window, AD-10).
    /// </summary>
    protected virtual long CloseTarget(TSession session) => session.Hwnd;

    /// <summary>
    /// The exit code that goes into <see cref="ProcessExited.ExitCode"/> when the watcher reports the exit of <paramref name="process"/>; <c>null</c> by default
    /// (the field stays empty). A host that gives it reads the code here and returns <c>null</c> when it cannot be read.
    /// </summary>
    protected virtual int? ExitCodeOf(TSession session, IHostProcess process) => null;

    /// <summary>
    /// Called once for each session that has a process and an exit watcher (a start that got its window, an adoption), before the watcher starts to wait.
    /// The default does nothing. Moonlight in app mode starts the observer of the window here (AD-15).
    /// </summary>
    protected virtual void OnSessionWatched(string appId, TSession session, IHostProcess process)
    {
    }

    /// <summary>
    /// Registers <paramref name="session"/> before the process starts, so a Stop from the gap is not lost, and closes the previous session of the app
    /// (<c>WM_CLOSE</c>, then a kill) instead of orphaning it. That close belongs to the <c>Starting</c> deadline, so it gets what is left of the window
    /// limit counted from <paramref name="received"/> (DW-385). Returns <c>false</c> when the previous process survived the close: the host keeps the
    /// previous session, and the caller fails the start and runs no second process.
    /// </summary>
    protected async Task<bool> RegisterForStartAsync(string appId, TSession session, long received)
    {
        TSession? previous;
        lock (_gate)
        {
            _sessions.Remove(appId, out previous);

            // In the same section as the removal: the old process exiting after this point must not send ProcessExited during the new
            // `Starting`, because the Orchestrator would go to `Failed`.
            if (previous is not null)
            {
                previous.Stopping = true;
                previous.StopRequested = true;
            }

            // A new session process: an old exit report must not silence its ProcessExited.
            _exitsReported.Remove(appId);
            _sessions[appId] = session;
        }

        if (previous is null)
        {
            return true;
        }

        bool survived;
        try
        {
            await CloseAndKillAsync(previous, () => _windowTimeout - _time.GetElapsedTime(received)).ConfigureAwait(false);

            // The close may end inside a timer callback (the grace period of the close runs on a timer). The rest of the start blocks in the wait for
            // the window, so it moves to the pool instead of holding the thread of the timer.
            await Task.Yield();
            survived = previous.Process is { HasExited: false };
        }
        catch
        {
            Retain(appId, previous, failedStart: session);
            throw;
        }

        if (survived)
        {
            Retain(appId, previous, failedStart: session);
        }

        return !survived;
    }

    /// <summary>
    /// Removes only <paramref name="session"/> (by reference): a newer start may have written the next one already. A session that a Stop or a restart
    /// took and the host then kept (<see cref="Retain"/>) stays: its process is alive.
    /// </summary>
    protected void Unregister(string appId, TSession session)
    {
        lock (_gate)
        {
            if (!session.StopRequested && _sessions.TryGetValue(appId, out var current) && ReferenceEquals(current, session))
            {
                _sessions.Remove(appId);
            }
        }
    }

    /// <summary>
    /// Ticket 2.12: the process of <paramref name="session"/> was not seen to end, so the host keeps the session. It stays <see cref="HostSession.Stopping"/>
    /// (no fact of a window goes out), and a new wait reports its end. A newer session of the app keeps its place; <paramref name="failedStart"/> is the
    /// session of a start that gives up, and it is replaced.
    /// </summary>
    private void Retain(string appId, TSession session, TSession? failedStart = null)
    {
        if (session.Process is not { } process)
        {
            return;
        }

        lock (_gate)
        {
            if (_sessions.TryGetValue(appId, out var current) && !ReferenceEquals(current, failedStart))
            {
                return;
            }

            _sessions[appId] = session;
        }

        // After the registration: an end between the read of the process and here is caught by this wait.
        AwaitExit(appId, session, process);
    }

    /// <summary>
    /// Graceful close (<c>WM_CLOSE</c> to the attached window, up to 5 s for the root to exit), then killing the whole process tree and waiting up
    /// to 5 s for the root. The caller has marked the session as stopping. <paramref name="left"/> gives the time the caller still has; with less than
    /// the two limits together each of them shrinks in proportion (DW-385).
    /// </summary>
    protected async Task<StopOutcome> CloseAndKillAsync(TSession session, Func<TimeSpan> left)
    {
        if (session.Process is not { } process)
        {
            return new StopOutcome(false, "none");
        }

        var graceful = await ProcessTreeStop.CloseThenKillAsync(
            process,
            CloseTarget(session),
            _postClose,
            _time,
            _log,
            HostSource,
            HostStopBudget.Limit(HostTimes.GracefulClose, HostTimes.GracefulClose + HostTimes.KillExit, left()),
            () => HostStopBudget.Limit(HostTimes.KillExit, HostTimes.KillExit, left())).ConfigureAwait(false);
        return graceful ? new StopOutcome(true, "close") : new StopOutcome(false, "kill");
    }

    /// <summary>
    /// The window of a started process: waits until <c>_windowTimeout</c> after <paramref name="received"/>; the process exiting or the session being
    /// stopped ends the wait at once. The wait ends on the clock without a last look, so a window that came up during the final poll sleep (or a wait
    /// whose budget was used up before it began) would be killed as <c>windowTimeout</c>: one more search before the session is given up.
    /// </summary>
    protected WindowInfo? FindStartedWindow(string appId, TSession session, IHostProcess process, long received)
    {
        var window = session.Stopping ? null : WindowWait.FindWindow(
            () => FindWindow(appId, process.Id),
            () => process.HasExited,
            () => session.Stopping,
            () => Task.Delay(HostTimes.Poll, _time).GetAwaiter().GetResult(),
            () => _time.GetElapsedTime(received),
            _windowTimeout);

        if (window is null && !session.Stopping && !process.HasExited)
        {
            window = FindWindow(appId, process.Id);
        }

        return window;
    }

    /// <summary>
    /// Reports the window of a process this instance started: the fact, <see cref="CommandCompleted"/> and the exit watcher. <c>false</c> when a Stop
    /// or a newer start took the session before the report (DW-320): nothing goes out, and the caller fails the start as <c>stoppedDuringStart</c>.
    /// </summary>
    protected bool TryReportStarted(StartApp command, TSession session, IHostProcess process, WindowInfo window)
    {
        var elevated = TryReadElevated(command.AppId, ElevationPid(session, window));
        if (!TryPostWindow(command.AppId, session, window, process.Id, session.Adopted, elevated, logAttached: true, () => _post(new CommandCompleted(command.CmdId))))
        {
            return false;
        }

        WatchExit(command.AppId, session, process);
        return true;
    }

    /// <summary>
    /// Finds a live process of the entry that has a window and no owner here, registers it as the session, posts the fact of its window (after the
    /// <c>appWindowAttached</c> entry with <c>adopted: true</c>) and calls <paramref name="reported"/>, before the exit watcher starts. <paramref name="roots"/> come from the search of the host; a root without a window or that cannot be opened is skipped (the host
    /// logs it in <see cref="OnAdoptionSkipped"/>) and the first root in the list that qualifies wins. Returns <c>false</c> when nothing was adopted,
    /// also when an app that got a session meanwhile keeps it (the first registration wins).
    /// </summary>
    protected bool TryAdopt(
        string appId,
        IReadOnlyList<int> roots,
        IReadOnlyList<KeyValuePair<int, int>> parents,
        string trigger,
        Func<TSession> createSession,
        global::System.Action? reported)
    {
        if (roots.Count == 0)
        {
            return false;
        }

        var snapshot = _windows.EnumerateTopLevel().ToList();
        foreach (var pid in roots)
        {
            if (PickWindow(appId, snapshot, WindowTreePicker.Descendants(pid, parents)) is not { } window)
            {
                OnAdoptionSkipped(appId, pid, "noWindow", trigger);
                continue;
            }

            var process = OpenCandidate(pid);
            if (process is null)
            {
                OnAdoptionSkipped(appId, pid, "processGone", trigger);
                continue;
            }

            var adopted = createSession();
            adopted.Process = process;
            adopted.Adopted = true;
            var elevated = TryReadElevated(appId, ElevationPid(adopted, window));
            bool registered;

            // The registration and the facts are one section, so no Stop falls between them (DW-320).
            lock (_gate)
            {
                registered = !_sessions.ContainsKey(appId);
                if (registered)
                {
                    // A new session process: an old exit report must not silence its ProcessExited.
                    _exitsReported.Remove(appId);
                    _sessions[appId] = adopted;
                    TryPostWindow(appId, adopted, window, pid, adopted: true, elevated, logAttached: true, reported);
                }
            }

            if (!registered)
            {
                process.Dispose();
                return false;
            }

            WatchExit(appId, adopted, process);
            return true;
        }

        return false;
    }

    /// <summary>The host logs a candidate it skipped (<paramref name="reason"/> <c>noWindow</c> or <c>processGone</c>); the default is silence.</summary>
    protected virtual void OnAdoptionSkipped(string appId, int pid, string reason, string trigger)
    {
    }

    /// <summary>
    /// The start of an app that already has a live process: reports it (<see cref="AppWindowAttached"/>, <see cref="CommandCompleted"/>) and starts
    /// nothing. The process is the session an earlier <see cref="ProbeExisting"/> adopted, or one found now by <paramref name="adopt"/> when the
    /// start came first; a search that throws is logged and the start goes on as a new process. <paramref name="adopt"/> gets the call that follows
    /// the fact of the window.
    /// </summary>
    protected bool TryReportExisting(StartApp command, Func<global::System.Action, bool> adopt)
    {
        ArgumentNullException.ThrowIfNull(adopt);

        try
        {
            // One read of the session map gives the session. A session that a probe registers after this read is handled by the fallback below; a
            // second read in between would let that probe's session look like an own or starting one, and would miss a session a Stop took meanwhile.
            if (CurrentSession(command.AppId) is { } session)
            {
                // An adopted session is reported; another kind (own, starting, stopping) is closed by the regular start, as before.
                return ReportAdoptedSession(command, session);
            }

            if (adopt(() => _post(new CommandCompleted(command.CmdId))))
            {
                return true;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSearchFailed(command.AppId, ex);
            return false;
        }

        // The search lost the registration to a probe that adopted the same process a moment earlier.
        return CurrentSession(command.AppId) is { } registered && ReportAdoptedSession(command, registered);
    }

    /// <summary>The session of the app, also one that is starting, or <c>null</c>.</summary>
    protected TSession? CurrentSession(string appId)
    {
        lock (_gate)
        {
            return _sessions.GetValueOrDefault(appId);
        }
    }

    /// <summary>
    /// The process of <paramref name="pid"/> when it can be opened and is still alive; <c>null</c> otherwise (also when reading its state throws), and
    /// the object of a process that is not taken is disposed (DW-391).
    /// </summary>
    protected IHostProcess? OpenCandidate(int pid)
    {
        IHostProcess? process = null;
        try
        {
            process = _openProcess(pid);
            if (process is { HasExited: false })
            {
                return process;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A process whose state cannot be read is no candidate.
        }

        process?.Dispose();
        return null;
    }

    /// <summary>
    /// Whether the process <paramref name="pid"/> runs as administrator (AD-26, UX-22); <c>null</c> changes nothing. The default reads nothing:
    /// only <c>NativeAppHost</c> does.
    /// </summary>
    protected virtual bool? ReadElevated(int pid) => null;

    /// <summary>The game of an adopted client of the game session, for the fact of its window (AD-30); <c>null</c> for every other session.</summary>
    protected virtual AttachedGame? GameOf(TSession session) => null;

    /// <summary>Whether a start may report the adopted <paramref name="session"/> in place of a new process; <c>MoonlightHost</c> checks the target (AD-30).</summary>
    protected virtual bool MayReport(StartApp command, TSession session) => true;

    /// <summary>The processes of every session of this host, also of one that is starting or being closed.</summary>
    protected List<int> SessionProcessIds()
    {
        lock (_gate)
        {
            return _sessions.Values.Select(session => session.Process).OfType<IHostProcess>().Select(process => process.Id).ToList();
        }
    }

    /// <summary>
    /// The process whose elevation the fact of <paramref name="window"/> says; by default the process that owns the window. <c>NativeAppHost</c> takes the
    /// activated process of a program of the Store, because <c>ApplicationFrameHost</c> owns its frame.
    /// </summary>
    protected virtual int ElevationPid(TSession session, WindowInfo window) => window.Pid;

    /// <summary>
    /// The one place that posts the fact of a window (DW-320, DW-607). The check and the post are one section under the gate, like the exit watcher's:
    /// nothing goes out for a session that is stopping, whose exit was reported or that is no longer the app's (<c>false</c>). So no fact of a window
    /// follows the <see cref="ProcessExited"/> of the same process, and no Stop falls between the window of the session and its fact.
    /// <c>elevated</c> of the session goes only from <c>false</c> to <c>true</c>, and the first <c>true</c> gives one <c>programElevated</c> entry; the
    /// caller reads <paramref name="elevated"/> before, because the host reads no process under the gate. <paramref name="completed"/> runs in the same
    /// section, after the fact.
    /// </summary>
    private bool TryPostWindow(
        string appId,
        TSession session,
        WindowInfo window,
        int rootPid,
        bool adopted,
        bool? elevated,
        bool logAttached,
        global::System.Action? completed)
    {
        lock (_gate)
        {
            if (session.Stopping || session.ExitReported || !_sessions.TryGetValue(appId, out var current) || !ReferenceEquals(current, session))
            {
                return false;
            }

            session.Hwnd = window.Hwnd;
            if (logAttached)
            {
                LogAttached(appId, window, rootPid, adopted);
            }

            if (session.Elevated != true && elevated == true)
            {
                _log.Warn(HostSource, "programElevated", new Dictionary<string, object?> { ["appId"] = appId });
            }

            session.Elevated = session.Elevated == true ? true : elevated ?? session.Elevated;
            _post(new AppWindowAttached(appId, window.Hwnd, rootPid, adopted, session.Elevated, Game: GameOf(session)));
            completed?.Invoke();
            return true;
        }
    }

    // A read that throws is no failure of the start: the fact goes out with what the session had.
    private bool? TryReadElevated(string appId, int pid)
    {
        try
        {
            return ReadElevated(pid);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Info(HostSource, "elevationReadFailed", new Dictionary<string, object?> { ["appId"] = appId, ["error"] = ex.GetType().Name });
            return null;
        }
    }

    protected void LogAttached(string appId, WindowInfo window, int rootPid, bool adopted)
    {
        _log.Info(HostSource, "appWindowAttached", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["hwnd"] = window.Hwnd,
            ["class"] = window.ClassName,
            ["rootPid"] = rootPid,
            ["adopted"] = adopted,
        });
    }

    protected void WatchExit(string appId, TSession session, IHostProcess process)
    {
        try
        {
            OnSessionWatched(appId, session, process);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(HostSource, _names.WatchFailed, ex, new Dictionary<string, object?> { ["appId"] = appId });
        }

        AwaitExit(appId, session, process);
    }

    /// <summary>Waits in the background for the end of <paramref name="process"/> and reports it, unless the one who is stopping the session reports it.</summary>
    private void AwaitExit(string appId, TSession session, IHostProcess process)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                var exitCode = ReadExitCode(session, process);

                // DW-58: decision, flag, deregistration and ProcessExited in one section under `_gate` (the DW-3 rule of the browser host).
                // `_post` only enqueues to the loop, so it does not block under the lock.
                lock (_gate)
                {
                    // A stopping session that is not the app's: the stop or the start that took it reports the end, or an earlier wait did. A kept
                    // session (ticket 2.12) is stopping and still the app's.
                    var registered = _sessions.TryGetValue(appId, out var current) && ReferenceEquals(current, session);
                    if (session.Stopping && !registered)
                    {
                        return;
                    }

                    session.ExitReported = true;
                    if (registered)
                    {
                        _sessions.Remove(appId);
                        _exitsReported.Add(appId);
                    }

                    var entry = new Dictionary<string, object?>
                    {
                        ["appId"] = appId,
                        ["cause"] = "exit",
                    };
                    if (exitCode is { } code)
                    {
                        entry["exitCode"] = code;
                    }

                    _log.Info(HostSource, "processExited", entry);
                    _post(new ProcessExited(appId, exitCode));
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _log.Error(HostSource, _names.WatchFailed, ex, new Dictionary<string, object?> { ["appId"] = appId });
            }
        });
    }

    /// <summary>The code for <see cref="ProcessExited"/> from <see cref="ExitCodeOf"/>; a read that throws gives <c>null</c> (the fact still goes out).</summary>
    private int? ReadExitCode(TSession session, IHostProcess process)
    {
        try
        {
            return ExitCodeOf(session, process);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reports a change of the window of a live session of the same process (AD-15, "Zmiana okna"): the session gets <paramref name="window"/> and
    /// <see cref="AppWindowAttached"/> goes out with the session's <c>adopted</c> flag, by the rule of <see cref="TryPostWindow"/>. Returns the previous handle of the session, or
    /// <c>null</c> when nothing was reported (the session is stopping, its exit was reported, a newer session replaced it, or the window is the one it has).
    /// </summary>
    protected long? TryReportWindowChange(string appId, TSession session, int rootPid, WindowInfo window)
    {
        var elevated = TryReadElevated(appId, ElevationPid(session, window));
        lock (_gate)
        {
            if (session.Hwnd == window.Hwnd)
            {
                return null;
            }

            var previous = session.Hwnd;
            return TryPostWindow(appId, session, window, rootPid, session.Adopted, elevated, logAttached: false, completed: null) ? previous : null;
        }
    }

    /// <summary>
    /// Posts a fact of a live session by the rule of <see cref="TryPostWindow"/>: nothing for a session that is stopping, whose exit was reported or that is
    /// no longer the app's (<c>false</c>), so no fact follows its <see cref="ProcessExited"/>.
    /// </summary>
    protected bool TryPostSessionFact(string appId, TSession session, IOrchestratorMessage fact)
    {
        lock (_gate)
        {
            if (session.Stopping || session.ExitReported || !_sessions.TryGetValue(appId, out var current) || !ReferenceEquals(current, session))
            {
                return false;
            }

            _post(fact);
            return true;
        }
    }

    /// <summary>An unexpected exception of a command: the entry named by the host and <see cref="ErrorCode.Unexpected"/>.</summary>
    protected void Fail(Command command, Exception ex)
    {
        _log.Error(HostSource, _names.CommandFailed, ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    protected void LogSearchFailed(string appId, Exception ex) =>
        _log.Error(HostSource, _names.AdoptionSearchFailed, ex, new Dictionary<string, object?> { ["appId"] = appId });

    private void LogProbeFailed(ProbeExisting command, Exception ex) =>
        _log.Error(HostSource, _names.ProbeFailed, ex, new Dictionary<string, object?> { ["appId"] = command.AppId });

    private void ProbeSafe(ProbeExisting command)
    {
        try
        {
            ProbeCore(command);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogProbeFailed(command, ex);
        }
    }

    /// <summary>
    /// The own session of the app in a probe: re-reports its window when it is alive (a session still starting has no process yet, and Start reports
    /// its window itself). Returns <c>true</c> when the app has a session, whatever came of the re-report.
    /// </summary>
    protected bool ProbeOwnSession(ProbeExisting command)
    {
        TSession? session;
        lock (_gate)
        {
            _sessions.TryGetValue(command.AppId, out session);
        }

        if (session is null)
        {
            return false;
        }

        if (session.Process is { } own && !own.HasExited && FindWindow(command.AppId, own.Id) is { } ownWindow)
        {
            // The session keeps the window it reported, so the close target and the observer of the window agree with the Orchestrator.
            var elevated = TryReadElevated(command.AppId, ElevationPid(session, ownWindow));
            TryPostWindow(command.AppId, session, ownWindow, own.Id, session.Adopted, elevated, logAttached: false, completed: null);
        }

        return true;
    }

    /// <summary>
    /// Reports <paramref name="session"/> with its window when it is a live adopted one; <c>false</c> when it is not, its window is gone or the read of
    /// the window throws (logged). A Stop or a newer start that takes the session meanwhile ends this start (<see cref="FailStoppedStart"/>,
    /// <c>true</c>), so it launches no client (DW-320).
    /// </summary>
    private bool ReportAdoptedSession(StartApp command, TSession session)
    {
        if (session is not { Adopted: true, Process: { } process } || !MayReport(command, session))
        {
            return false;
        }

        try
        {
            if (!process.HasExited && FindWindow(command.AppId, process.Id) is { } window)
            {
                var elevated = TryReadElevated(command.AppId, ElevationPid(session, window));
                if (TryPostWindow(
                    command.AppId, session, window, process.Id, adopted: true, elevated, logAttached: true, () => _post(new CommandCompleted(command.CmdId))))
                {
                    return true;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSearchFailed(command.AppId, ex);
        }

        if (!session.StopRequested)
        {
            return false;
        }

        FailStoppedStart(command);
        return true;
    }

    private async Task StopCoreAsync(StopApp command, long received)
    {
        try
        {
            TSession? session;
            bool exitReported;
            lock (_gate)
            {
                // Marked in the section that removes it: from here on the session gets no fact of a window (DW-320) and no exit of the watcher.
                if (_sessions.Remove(command.AppId, out session))
                {
                    session.Stopping = true;
                    session.StopRequested = true;
                }

                exitReported = _exitsReported.Remove(command.AppId);
            }

            if (session is not null)
            {
                IReadOnlyDictionary<string, object?> fields;
                IHostProcess? survivor;
                try
                {
                    fields = await StopSessionAsync(session, command, () => HostStopBudget.Left(_stoppingTimeout, _time.GetElapsedTime(received)))
                        .ConfigureAwait(false);

                    // Ticket 2.12: the end of the process is the one proof of the stop. A refused kill, a wait that ran out and a state that Windows
                    // does not give leave the program as running.
                    survivor = session.Process is { HasExited: false } alive ? alive : null;
                }
                catch
                {
                    Retain(command.AppId, session);
                    throw;
                }

                var data = new Dictionary<string, object?>
                {
                    ["appId"] = command.AppId,
                    ["cmdId"] = command.CmdId,
                };
                if (survivor is not null)
                {
                    data["pid"] = survivor.Id;
                }

                foreach (var (key, value) in fields)
                {
                    data[key] = value;
                }

                if (survivor is not null)
                {
                    _log.Info(HostSource, "appStopFailed", data);
                    Retain(command.AppId, session);
                    _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
                    return;
                }

                _log.Info(HostSource, "appStopped", data);
            }

            // DW-58: the watcher sets the flag and sends the fact in one section under `_gate`, and after `Stopping` it stays silent. A flag seen
            // here means the fact is already queued before CommandCompleted; no flag means we send it only here.
            lock (_gate)
            {
                exitReported |= session?.ExitReported == true;
                if (exitReported)
                {
                    _log.Info(HostSource, "exitAlreadyReported", new Dictionary<string, object?>
                    {
                        ["appId"] = command.AppId,
                        ["cmdId"] = command.CmdId,
                    });
                }
                else
                {
                    _log.Info(HostSource, "processExited", new Dictionary<string, object?>
                    {
                        ["appId"] = command.AppId,
                        ["cause"] = "stop",
                    });
                    _post(new ProcessExited(command.AppId));
                }
            }

            _post(new CommandCompleted(command.CmdId));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }
}
