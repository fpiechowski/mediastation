using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Platform.System;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Moonlight;

/// <summary>
/// Production host of <c>moonlight</c> apps (AD-4, AD-5, AD-11, ticket 10.3; it replaces the dev harness): starts
/// <c>Moonlight.exe stream &lt;host&gt; &lt;app&gt; --display-mode borderless --mute-on-focus-loss</c> from the entry, finds the stream window
/// (class <see cref="MoonlightCli.StreamWindowClass"/>) in the process tree and reports <see cref="AppWindowAttached"/>, and on
/// <see cref="StopApp"/> of a live session with a window runs <c>Moonlight.exe quit &lt;host&gt;</c> (AD-10), waits up to <see cref="QuitTimeout"/> for the
/// client to end and, only after that limit, posts <c>WM_CLOSE</c> to the window and kills the tree after a grace period, then reports
/// <see cref="ProcessExited"/> right after the client's exit (ticket 10.6; the "Closing" badge goes away with it, DW-266). A failed <c>quit</c>
/// gives one <c>moonlightQuitFailed</c> warning and does not shorten the wait. A stop without a window, a restart and a stop without a session keep
/// the <c>WM_CLOSE</c> and kill path.
/// The Qt connection window that shows first is not the app window (DW-47, bug 5.8), so the class is explicit. It never switches the monitor mode (S11).
/// <see cref="RenewSession"/> and every <c>SendPage*</c> command stay silent (the stream has no page). <see cref="ProbeExisting"/> re-reports the
/// own live window and, without a session, adopts a live client left by a previous MediaStation instance (ticket 10.7, AD-10): the process whose image
/// is the resolved client and whose command line is <c>stream &lt;host&gt; &lt;app&gt;</c> of the entry, with a visible <c>SDL_app</c> window of its own
/// in its tree; it is reported as <see cref="AppWindowAttached"/> and logged with <c>adopted: true</c>, and the Orchestrator decides the state and the
/// audio rule. A client without that window (the session ended on the host side) or with another command line is left alone (silence). A <see cref="StartApp"/>
/// does the same search before it starts a process, so an OK that comes before the probe does not start a second <c>stream</c>. The exit of MediaStation
/// never stops the client (AD-17: no job object, no stop on exit). The host reports facts and never raises a window itself
/// (AD-14, AD-15). Work runs on background tasks, so the port methods do not block the Orchestrator loop, and no exception crosses the port (AD-4).
/// <see cref="ProcessExited"/> is sent at most once per started process (DW-58, the rule of <c>NativeAppHost</c>): a Stop after an exit the watcher
/// already reported logs <c>exitAlreadyReported</c> and sends only <see cref="CommandCompleted"/>. The <c>adopted</c> flag goes to the
/// <c>appWindowAttached</c> log entry, because the fact record is DW-191's.
/// A start that cannot succeed ends in <see cref="CommandFailed"/> with <see cref="ErrorCode.ClientNotFound"/> (no client file) or
/// <see cref="ErrorCode.WindowNotFound"/> (no stream window within the window timeout, which stays below the <c>Starting</c> deadline); the host
/// logs the diagnostics as <c>moonlightStartFailed</c> at info, and the Orchestrator loop's <c>commandFailed</c> is the one warning of the attempt (ticket 10.4).
/// </summary>
internal sealed class MoonlightHost : IAppHostPort
{
    /// <summary>Source of the host's log entries.</summary>
    public const string Src = "host";

    /// <summary>How long the client gets to end after <c>quit</c>; a constant of the host, not a setting, like the 3 s <c>prepareClose</c> of AD-14.</summary>
    internal static readonly TimeSpan QuitTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long the client gets to end by itself once its stream window is gone (ticket 10.13, DW-309). The real client keeps its Qt
    /// "connection terminated" window alive after the host cancelled the session, so it is killed after this grace. It stays below
    /// <see cref="GracefulCloseTimeout"/>, so a window that disappears just before the limit still ends the stop inside <see cref="StopBudget"/>.
    /// </summary>
    internal static readonly TimeSpan QuitSettleTimeout = TimeSpan.FromSeconds(3);

    internal static readonly TimeSpan GracefulCloseTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan KillExitTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>The worst case of one stop: <c>quit</c> limit, <c>WM_CLOSE</c> grace and the wait after the kill. It must stay below <c>stoppingTimeout</c> (default 45 s).</summary>
    internal static TimeSpan StopBudget => QuitTimeout + GracefulCloseTimeout + KillExitTimeout;

    private readonly ILog _log;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly IReadOnlyDictionary<string, MoonlightApp> _apps;
    private readonly IWindowApi _windows;
    private readonly Func<IReadOnlyList<KeyValuePair<int, int>>> _processParents;
    private readonly Func<string?> _configuredExe;
    private readonly string _programFiles;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<IEnumerable<string>> _environmentNames;
    private readonly Func<ProcessStartInfo, IBrowserProcess?> _startProcess;
    private readonly Func<IReadOnlyList<ProcessCommandLine>> _processes;
    private readonly Func<int, IBrowserProcess?> _openProcess;
    private readonly Func<long, bool> _postClose;
    private readonly Func<IReadOnlyList<string>> _clientLogLines;
    private readonly Func<DateTimeOffset, IReadOnlyList<string>> _quitLogLines;
    private readonly TimeProvider _time;
    private readonly TimeSpan _windowTimeout;
    private readonly object _gate = new();
    private readonly Dictionary<string, Session> _sessions = new(StringComparer.Ordinal);

    /// <summary>Apps whose exit the watcher reported and that got neither a Stop nor a new session since; under <see cref="_gate"/>.</summary>
    private readonly HashSet<string> _exitsReported = new(StringComparer.Ordinal);

    internal MoonlightHost(
        ILog log,
        Action<IOrchestratorMessage> post,
        IReadOnlyDictionary<string, MoonlightApp> apps,
        IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processParents,
        Func<string?> configuredExe,
        string programFiles,
        Func<string, bool> fileExists,
        Func<IEnumerable<string>> environmentNames,
        Func<ProcessStartInfo, IBrowserProcess?> startProcess,
        Func<IReadOnlyList<ProcessCommandLine>> processes,
        Func<int, IBrowserProcess?> openProcess,
        Func<long, bool> postClose,
        Func<IReadOnlyList<string>> clientLogLines,
        Func<DateTimeOffset, IReadOnlyList<string>> quitLogLines,
        TimeProvider time,
        TimeSpan windowTimeout)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(processParents);
        ArgumentNullException.ThrowIfNull(configuredExe);
        ArgumentException.ThrowIfNullOrWhiteSpace(programFiles);
        ArgumentNullException.ThrowIfNull(fileExists);
        ArgumentNullException.ThrowIfNull(environmentNames);
        ArgumentNullException.ThrowIfNull(startProcess);
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentNullException.ThrowIfNull(openProcess);
        ArgumentNullException.ThrowIfNull(postClose);
        ArgumentNullException.ThrowIfNull(clientLogLines);
        ArgumentNullException.ThrowIfNull(quitLogLines);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(windowTimeout, TimeSpan.Zero);

        _log = log;
        _post = post;
        _apps = apps;
        _windows = windows;
        _processParents = processParents;
        _configuredExe = configuredExe;
        _programFiles = programFiles;
        _fileExists = fileExists;
        _environmentNames = environmentNames;
        _startProcess = startProcess;
        _processes = processes;
        _openProcess = openProcess;
        _postClose = postClose;
        _clientLogLines = clientLogLines;
        _quitLogLines = quitLogLines;
        _time = time;
        _windowTimeout = windowTimeout;
    }

    /// <summary>Starts the client and waits for the stream window in the background; the result comes back as an Event with the same <c>cmdId</c>.</summary>
    public void Start(StartApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        // The window timeout counts from here, where the command arrives, not from the process start: the thread-pool dispatch, the stop of
        // a previous session and Process.Start come out of the same budget as the Starting deadline (ticket 10.4 review).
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
    /// Closes the stream in the background (<c>quit</c> with a 30 s limit, then <c>WM_CLOSE</c> and the process tree) and confirms with <see cref="CommandCompleted"/>, preceded by
    /// <see cref="ProcessExited"/> unless the watcher reported that exit already; no session is success too (nothing to close).
    /// </summary>
    public void Stop(StopApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => StopCoreAsync(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Re-reports the window of the own live session; without a session it adopts a live client of the entry (ticket 10.7) and stays silent when
    /// there is none. The search is slow, so it runs off the Orchestrator loop.
    /// </summary>
    public void Probe(ProbeExisting command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => ProbeCore(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "moonlightProbeFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
        }
    }

    /// <summary>A stream has no session to renew: silence is the right answer.</summary>
    public void Renew(RenewSession command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A stream has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendAction(SendPageAction command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A stream has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendBack(SendPageBack command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A stream has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendPause(SendPagePause command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A stream has no page: it stays silent like <see cref="Renew"/>, and <see cref="StopApp"/> gets its deadline in the Orchestrator.</summary>
    public void SendPrepareClose(SendPagePrepareClose command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A stream has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendOsk(SendPageOsk command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    private async Task StopCoreAsync(StopApp command)
    {
        try
        {
            Session? session;
            bool exitReported;
            lock (_gate)
            {
                _sessions.Remove(command.AppId, out session);
                exitReported = _exitsReported.Remove(command.AppId);
            }

            if (session is not null)
            {
                var outcome = await StopSessionWithQuitAsync(session, command).ConfigureAwait(false);
                _log.Info(Src, "appStopped", new Dictionary<string, object?>
                {
                    ["appId"] = command.AppId,
                    ["cmdId"] = command.CmdId,
                    ["graceful"] = outcome.Graceful,
                    ["stage"] = outcome.Stage,
                });
            }

            // DW-58: the watcher sets the flag and sends the fact in one section under `_gate`, and after `Stopping` it stays silent. A flag seen
            // here means the fact is already queued before CommandCompleted; no flag means we send it only here.
            lock (_gate)
            {
                exitReported |= session?.ExitReported == true;
                if (exitReported)
                {
                    _log.Info(Src, "exitAlreadyReported", new Dictionary<string, object?>
                    {
                        ["appId"] = command.AppId,
                        ["cmdId"] = command.CmdId,
                    });
                }
                else
                {
                    _log.Info(Src, "processExited", new Dictionary<string, object?>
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

    private void ProbeCore(ProbeExisting command)
    {
        try
        {
            Session? session;
            lock (_gate)
            {
                _sessions.TryGetValue(command.AppId, out session);
            }

            if (session is not null)
            {
                // Own session: either still starting (Process not set yet, and Start reports the window itself) or alive.
                if (session.Process is { } own && !own.HasExited && FindWindow(own.Id) is { } ownWindow)
                {
                    _post(new AppWindowAttached(command.AppId, ownWindow.Hwnd, own.Id));
                }

                return;
            }

            // No session: a client left by the previous MediaStation instance may still stream (ticket 10.7). Without the client file or an
            // entry there is nothing to compare an image path with.
            if (!_apps.TryGetValue(command.AppId, out var app)
                || MoonlightCli.ResolveExecutable(_configuredExe(), _programFiles, _fileExists) is not { } exe)
            {
                return;
            }

            TryAdopt(
                app,
                exe,
                "probe",
                (window, pid) => _post(new AppWindowAttached(command.AppId, window.Hwnd, pid)));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "moonlightProbeFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
        }
    }

    private async Task StartCoreAsync(StartApp command, long received)
    {
        try
        {
            if (!_apps.TryGetValue(command.AppId, out var app))
            {
                FailWith(command, "unknownApp");
                return;
            }

            var configured = _configuredExe();
            if (MoonlightCli.ResolveExecutable(configured, _programFiles, _fileExists) is not { } exe)
            {
                FailWith(command, "clientNotFound", new Dictionary<string, object?>
                {
                    ["path"] = configured ?? MoonlightCli.DefaultExecutable(_programFiles),
                });
                return;
            }

            // A client that still streams this entry (left by a previous MediaStation instance) is reported, not started a second time.
            if (TryReportExisting(command, app, exe))
            {
                return;
            }

            var launch = MoonlightCli.BuildLaunch(exe, app.Host, app.App, _environmentNames());

            // The session is registered before the process starts, so a Stop from the gap is not lost; a second start of the same app
            // first closes the previous session instead of orphaning it.
            var session = new Session { Exe = exe, Host = app.Host };
            Session? previous;
            lock (_gate)
            {
                _sessions.Remove(app.Id, out previous);

                // In the same section as the removal: the old process exiting after this point must not send ProcessExited during the new
                // `Starting`, because the Orchestrator would go to `Failed`.
                if (previous is not null)
                {
                    previous.Stopping = true;
                    previous.StopRequested = true;
                }

                // A new session process: an old exit report must not silence its ProcessExited.
                _exitsReported.Remove(app.Id);
                _sessions[app.Id] = session;
            }

            if (previous is not null)
            {
                await StopSessionAsync(previous).ConfigureAwait(false);
            }

            var info = new ProcessStartInfo(exe) { UseShellExecute = false };
            foreach (var arg in launch.Args)
            {
                info.ArgumentList.Add(arg);
            }

            MoonlightCli.Apply(info, launch);

            IBrowserProcess? started = null;
            string? startError = null;
            try
            {
                started = _startProcess(info);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                startError = ex.Message;
            }
            finally
            {
                if (started is null)
                {
                    Unregister(app.Id, session);
                }
            }

            if (started is null)
            {
                FailWith(
                    command,
                    "processStartFailed",
                    startError is null ? null : new Dictionary<string, object?> { ["error"] = startError });
                return;
            }

            session.Process = started;

            _log.Info(Src, "appLaunch", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["commandLine"] = $"\"{exe}\" {string.Join(' ', launch.Args)}",
                ["args"] = launch.Args,
                ["workingDirectory"] = info.WorkingDirectory,
                ["removedEnvironment"] = launch.EnvironmentToRemove,
                ["pid"] = started.Id,
            });

            var window = session.Stopping ? null : WaitForWindow(session, started, received);

            // The wait ends on the clock without a last look, so a window that came up during the final poll sleep (or a wait whose budget was
            // used up before it began) would be killed as `windowTimeout`: one more search before the session is given up.
            if (window is null && !session.Stopping && !started.HasExited)
            {
                window = FindWindow(started.Id);
            }

            if (window is null || session.Stopping)
            {
                // Only our own session is removed (by reference): a newer start may have written the next one already.
                Unregister(app.Id, session);
                var stoppedFromOutside = session.StopRequested;
                var exitedEarly = started.HasExited;
                var reason = stoppedFromOutside ? "stoppedDuringStart" : exitedEarly ? "exitedBeforeWindow" : "windowTimeout";

                // The diagnostics are read before the kill, because the tree's windows go with it.
                var diagnostics = stoppedFromOutside ? null : TimeoutDiagnostics(started);
                session.Stopping = true;
                started.KillTree();
                FailWith(command, reason, diagnostics);
                return;
            }

            session.Hwnd = window.Hwnd;
            LogAttached(app.Id, window, started.Id, adopted: false);
            _post(new AppWindowAttached(app.Id, window.Hwnd, started.Id));
            _post(new CommandCompleted(command.CmdId));

            WatchExit(app.Id, session, started);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Finds a live client of the entry that has a stream window and no owner here, registers it as the session and calls
    /// <paramref name="report"/> with its window and root pid (after the <c>appWindowAttached</c> entry with <c>adopted: true</c>, before the exit watcher
    /// starts). A candidate without a stream window or that cannot be opened is skipped with a <c>moonlightAdoptionSkipped</c> info entry; the first
    /// candidate in pid order that qualifies wins. Returns <c>false</c> when nothing was adopted, also when an app that got a session meanwhile
    /// keeps it (the first registration wins). Slow (WMI): off the Orchestrator loop.
    /// </summary>
    private bool TryAdopt(MoonlightApp app, string exe, string trigger, Action<WindowInfo, int> report)
    {
        var parents = _processParents();
        var roots = MoonlightCli.AdoptionRoots(_processes(), parents, exe, app.Host, app.App);
        if (roots.Count == 0)
        {
            return false;
        }

        var snapshot = _windows.EnumerateTopLevel().ToList();
        foreach (var pid in roots)
        {
            if (WindowTreePicker.FindInTree(snapshot, parents, pid, MoonlightCli.StreamWindowClass) is not { } window)
            {
                LogAdoptionSkipped(app.Id, pid, "noStreamWindow", trigger);
                continue;
            }

            var process = OpenCandidate(pid);
            if (process is null)
            {
                LogAdoptionSkipped(app.Id, pid, "processGone", trigger);
                continue;
            }

            var adopted = new Session { Process = process, Exe = exe, Host = app.Host, Hwnd = window.Hwnd, Adopted = true };
            lock (_gate)
            {
                if (_sessions.ContainsKey(app.Id))
                {
                    return false;
                }

                // A new session process: an old exit report must not silence its ProcessExited.
                _exitsReported.Remove(app.Id);
                _sessions[app.Id] = adopted;
            }

            LogAttached(app.Id, window, pid, adopted: true);
            report(window, pid);
            WatchExit(app.Id, adopted, process);
            return true;
        }

        return false;
    }

    /// <summary>The process of <paramref name="pid"/> when it can be opened and is still alive; <c>null</c> otherwise (also when reading its state throws).</summary>
    private IBrowserProcess? OpenCandidate(int pid)
    {
        try
        {
            return _openProcess(pid) is { HasExited: false } process ? process : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private void LogAdoptionSkipped(string appId, int pid, string reason, string trigger)
    {
        _log.Info(Src, "moonlightAdoptionSkipped", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["pid"] = pid,
            ["reason"] = reason,
            ["trigger"] = trigger,
        });
    }

    /// <summary>
    /// The start of an app that already has a live client: reports it (<see cref="AppWindowAttached"/>, <see cref="CommandCompleted"/>) and starts
    /// nothing. The client is the session an earlier <see cref="ProbeExisting"/> adopted, or one found now when the start came first; a search
    /// that throws is logged and the start goes on as a new <c>stream</c>.
    /// </summary>
    private bool TryReportExisting(StartApp command, MoonlightApp app, string exe)
    {
        try
        {
            if (ReportAdoptedSession(command, app))
            {
                return true;
            }

            lock (_gate)
            {
                // Another kind of session (own or starting) is closed by the regular start below, as before.
                if (_sessions.ContainsKey(app.Id))
                {
                    return false;
                }
            }

            if (TryAdopt(
                app,
                exe,
                "start",
                (window, pid) =>
                {
                    _post(new AppWindowAttached(app.Id, window.Hwnd, pid));
                    _post(new CommandCompleted(command.CmdId));
                }))
            {
                return true;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "moonlightAdoptionSearchFailed", ex, new Dictionary<string, object?> { ["appId"] = app.Id });
            return false;
        }

        // The search lost the registration to a probe that adopted the same client a moment earlier.
        try
        {
            return ReportAdoptedSession(command, app);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "moonlightAdoptionSearchFailed", ex, new Dictionary<string, object?> { ["appId"] = app.Id });
            return false;
        }
    }

    /// <summary>Reports the live adopted session of the app with its window; <c>false</c> when there is none or its window is gone.</summary>
    private bool ReportAdoptedSession(StartApp command, MoonlightApp app)
    {
        Session? session;
        lock (_gate)
        {
            _sessions.TryGetValue(app.Id, out session);
        }

        if (session is not { Adopted: true, Stopping: false, Process: { } process } || process.HasExited
            || FindWindow(process.Id) is not { } window)
        {
            return false;
        }

        session.Hwnd = window.Hwnd;
        LogAttached(app.Id, window, process.Id, adopted: true);
        _post(new AppWindowAttached(app.Id, window.Hwnd, process.Id));
        _post(new CommandCompleted(command.CmdId));
        return true;
    }

    /// <summary>
    /// Why no stream window came up: the stage (<c>handshake</c> or <c>windowAttach</c>), the last warning lines of the client's log and the
    /// tree's windows (<c>hwnd/pid/class/visible/owner</c>, no titles). A failure to read them must not hide the start failure itself.
    /// </summary>
    private IReadOnlyDictionary<string, object?>? TimeoutDiagnostics(IBrowserProcess process)
    {
        try
        {
            var tree = WindowTreePicker.Descendants(process.Id, _processParents());
            var snapshot = _windows.EnumerateTopLevel().ToList();
            var data = new Dictionary<string, object?>(MoonlightCli.TimeoutDiagnostics(snapshot, tree, MoonlightCli.StreamWindowClass, _clientLogLines()))
            {
                ["windows"] = snapshot
                    .Where(w => tree.Contains(w.Pid))
                    .Select(w => $"hwnd={w.Hwnd} pid={w.Pid} class={w.ClassName} visible={w.Visible} owner={w.HasOwner}")
                    .ToList(),
            };
            return data;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "moonlightDiagnosticsFailed", ex, new Dictionary<string, object?> { ["pid"] = process.Id });
            return null;
        }
    }

    private void LogAttached(string appId, WindowInfo window, int rootPid, bool adopted)
    {
        _log.Info(Src, "appWindowAttached", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["hwnd"] = window.Hwnd,
            ["class"] = window.ClassName,
            ["rootPid"] = rootPid,
            ["adopted"] = adopted,
        });
    }

    private void WatchExit(string appId, Session session, IBrowserProcess process)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);

                // DW-58: decision, flag, deregistration and ProcessExited in one section under `_gate` (the DW-3 rule of the browser host).
                // `_post` only enqueues to the loop, so it does not block under the lock.
                lock (_gate)
                {
                    if (session.Stopping)
                    {
                        return;
                    }

                    session.ExitReported = true;
                    if (_sessions.TryGetValue(appId, out var current) && ReferenceEquals(current, session))
                    {
                        _sessions.Remove(appId);
                        _exitsReported.Add(appId);
                    }

                    _log.Info(Src, "processExited", new Dictionary<string, object?>
                    {
                        ["appId"] = appId,
                        ["cause"] = "exit",
                    });
                    _post(new ProcessExited(appId));
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _log.Error(Src, "moonlightWatchFailed", ex, new Dictionary<string, object?> { ["appId"] = appId });
            }
        });
    }

    /// <summary>
    /// Waits for the stream window in the process tree until <c>_windowTimeout</c> after <paramref name="received"/> (the arrival of the
    /// <see cref="StartApp"/>); the process exiting or the session being stopped ends the wait at once.
    /// </summary>
    private WindowInfo? WaitForWindow(Session session, IBrowserProcess process, long received)
    {
        return WindowWait.FindWindow(
            () => FindWindow(process.Id),
            () => process.HasExited,
            () => session.Stopping,
            () => Task.Delay(PollInterval, _time).GetAwaiter().GetResult(),
            () => _time.GetElapsedTime(received),
            _windowTimeout);
    }

    private WindowInfo? FindWindow(int rootPid) =>
        WindowTreePicker.FindInTree(_windows.EnumerateTopLevel(), _processParents(), rootPid, MoonlightCli.StreamWindowClass);

    private void Unregister(string appId, Session session)
    {
        lock (_gate)
        {
            if (_sessions.TryGetValue(appId, out var current) && ReferenceEquals(current, session))
            {
                _sessions.Remove(appId);
            }
        }
    }

    /// <summary>Stage that ended the client: <c>quit</c> (it exited after the command), <c>close</c> (<c>WM_CLOSE</c>), <c>kill</c> (tree kill) or <c>none</c> (no process).</summary>
    private readonly record struct StopOutcome(bool Graceful, string Stage);

    private void MarkStopping(Session session)
    {
        // Under `_gate`, because the watcher decides on the report in a section under the same lock: after this point it stays silent.
        lock (_gate)
        {
            session.Stopping = true;
            session.StopRequested = true;
        }
    }

    /// <summary>The close of a previous session on restart: <c>WM_CLOSE</c> and kill, without <c>quit</c>. Returns whether the root exited on its own.</summary>
    private async Task<bool> StopSessionAsync(Session session)
    {
        MarkStopping(session);
        return (await CloseAndKillAsync(session).ConfigureAwait(false)).Graceful;
    }

    /// <summary>
    /// Stop of a live session (AD-10, ticket 10.13): <c>Moonlight.exe quit &lt;host&gt;</c>, then the first of three signals ends the wait (DW-309).
    /// The root exits by itself: stage <c>quit</c>, graceful. The host answers <c>quit</c> (<c>status_code</c> 200 in the log of that <c>quit</c>):
    /// <c>quit</c> is killed at once, because the answer is all the session on the host needs from it, and the wait goes on. The stream window is
    /// gone for two polls in a row (the real client then shows only its Qt "connection terminated" window and stays alive): <c>quit</c> is killed
    /// when the answer comes or, at the latest, after <see cref="QuitSettleTimeout"/>, and a root that is still alive then is killed too, stage
    /// <c>quit</c>, not graceful. When none of them comes in <see cref="QuitTimeout"/> the close of <see cref="CloseAndKillAsync"/> decides (the safety net).
    /// Only a session with an attached window and a live root gets <c>quit</c>.
    /// </summary>
    private async Task<StopOutcome> StopSessionWithQuitAsync(Session session, StopApp command)
    {
        MarkStopping(session);
        if (session.Process is not { } process || session.Hwnd == 0 || session.Exe is null || session.Host is null)
        {
            return await CloseAndKillAsync(session).ConfigureAwait(false);
        }

        if (process.HasExited)
        {
            return new StopOutcome(true, "quit");
        }

        var quitStartedAt = _time.GetUtcNow();
        var clock = _time.GetTimestamp();
        var quit = StartQuit(session, command);
        var quitReported = false;
        var exited = false;
        var timedOut = false;
        var settled = false;
        try
        {
            var answered = false;
            var windowGone = false;
            var missingReads = 0;
            long goneClock = 0;
            while (true)
            {
                // The wait for the exit is the poll: an exit ends it at once, a quiet interval ends it after PollInterval.
                if (await WaitForRootExitAsync(process, PollInterval).ConfigureAwait(false))
                {
                    exited = true;
                    break;
                }

                var elapsed = _time.GetElapsedTime(clock);
                if (!answered && IsAlive(quit) && MoonlightCli.IsQuitAnswered(ReadQuitLog(quitStartedAt)))
                {
                    answered = true;
                    LogQuitSignal("moonlightQuitAnswered", command, elapsed);
                    quitReported = true;
                    ReportQuitFailure(command, quit);
                    KillQuit(quit);
                }

                if (!windowGone)
                {
                    missingReads = StreamWindowMissing(session.Hwnd) ? missingReads + 1 : 0;
                    if (missingReads >= 2)
                    {
                        windowGone = true;
                        goneClock = _time.GetTimestamp();
                        LogQuitSignal("moonlightStreamWindowGone", command, elapsed);
                    }
                }

                // A window missing for one read gets one more look before the limit decides, so one that goes just before it is still seen.
                if (windowGone)
                {
                    if (_time.GetElapsedTime(goneClock) >= QuitSettleTimeout)
                    {
                        settled = true;
                        break;
                    }
                }
                else if (missingReads == 0 && elapsed >= QuitTimeout)
                {
                    timedOut = true;
                    break;
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The root cannot be observed: the close below decides, because the session is already removed.
        }
        finally
        {
            // The state of `quit` is read once, before it is killed (a kill gives its own exit code). A late `quit` must not outlive the stop,
            // because it would end the session of the next start.
            if (!quitReported)
            {
                ReportQuitFailure(command, quit);
            }

            KillQuit(quit);
        }

        if (exited)
        {
            return new StopOutcome(true, "quit");
        }

        if (settled)
        {
            // The window is gone and the client stays (its Qt error window): the session on the host is over, so the leftover process is cleaned by pid.
            await KillTreeAndWaitAsync(process).ConfigureAwait(false);
            return new StopOutcome(false, "quit");
        }

        if (timedOut)
        {
            _log.Info(Src, "moonlightQuitTimedOut", new Dictionary<string, object?>
            {
                ["appId"] = command.AppId,
                ["cmdId"] = command.CmdId,
                ["timeoutSeconds"] = QuitTimeout.TotalSeconds,
            });
        }

        return await CloseAndKillAsync(session).ConfigureAwait(false);
    }

    /// <summary>Waits up to <paramref name="span"/> for the root to exit; <c>true</c> when it did. A root that cannot be observed throws, as the exit wait does.</summary>
    private async Task<bool> WaitForRootExitAsync(IBrowserProcess process, TimeSpan span)
    {
        using var poll = new CancellationTokenSource(span, _time);
        try
        {
            await process.WaitForExitAsync(poll.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary><c>true</c> while the <c>quit</c> process runs; one that cannot be observed counts as gone (nothing to kill, nothing to read).</summary>
    private static bool IsAlive(IBrowserProcess? process)
    {
        try
        {
            return process is not null && !process.HasExited;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    /// <summary>The stream window does not exist or is not visible (a minimized window is visible, so it does not count).</summary>
    private bool StreamWindowMissing(long hwnd)
    {
        try
        {
            return !_windows.IsWindow(hwnd) || !_windows.IsVisible(hwnd);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>Lines of the log of the <c>quit</c> started at <paramref name="startedAt"/>; a reader that fails is an empty list.</summary>
    private IReadOnlyList<string> ReadQuitLog(DateTimeOffset startedAt)
    {
        try
        {
            return _quitLogLines(startedAt);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return [];
        }
    }

    private void LogQuitSignal(string message, StopApp command, TimeSpan afterQuit) =>
        _log.Info(Src, message, new Dictionary<string, object?>
        {
            ["appId"] = command.AppId,
            ["cmdId"] = command.CmdId,
            ["afterMs"] = (long)afterQuit.TotalMilliseconds,
        });

    /// <summary>Starts <c>quit &lt;host&gt;</c> with the client file of the session; <c>null</c> when it did not start (<see cref="ReportQuitFailure"/> reports it).</summary>
    private IBrowserProcess? StartQuit(Session session, StopApp command)
    {
        try
        {
            var launch = MoonlightCli.BuildQuitLaunch(session.Exe!, session.Host!, _environmentNames());
            var info = new ProcessStartInfo(launch.Exe) { UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden };
            foreach (var arg in launch.Args)
            {
                info.ArgumentList.Add(arg);
            }

            MoonlightCli.Apply(info, launch);
            var started = _startProcess(info);
            if (started is null)
            {
                return null;
            }

            _log.Info(Src, "moonlightQuit", new Dictionary<string, object?>
            {
                ["appId"] = command.AppId,
                ["cmdId"] = command.CmdId,
                ["host"] = session.Host,
                ["args"] = launch.Args,
                ["workingDirectory"] = info.WorkingDirectory,
                ["removedEnvironment"] = launch.EnvironmentToRemove,
                ["pid"] = started.Id,
            });
            return started;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>One warning without text when <c>quit</c> did not start or ended with a non-zero code; a <c>quit</c> that is still alive is not a failure.</summary>
    private void ReportQuitFailure(StopApp command, IBrowserProcess? quit)
    {
        var data = new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId };
        if (quit is null)
        {
            data["reason"] = "startFailed";
        }
        else if (TryGetFailureExitCode(quit) is int code)
        {
            data["reason"] = "exitCode";
            data["exitCode"] = code;
        }
        else
        {
            return;
        }

        _log.Warn(Src, "moonlightQuitFailed", data);
    }

    /// <summary>The exit code of a <c>quit</c> that ended with a non-zero code; <c>null</c> when it is alive, ended with 0 or cannot be observed.</summary>
    private static int? TryGetFailureExitCode(IBrowserProcess quit)
    {
        try
        {
            return quit.HasExited && quit.ExitCode is int code && code != 0 ? code : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static void KillQuit(IBrowserProcess? quit)
    {
        if (quit is null)
        {
            return;
        }

        try
        {
            if (!quit.HasExited)
            {
                quit.KillTree();
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The process ended in the meantime or cannot be observed: nothing left to kill.
        }
    }

    /// <summary>
    /// Graceful close (<c>WM_CLOSE</c> to the attached window, up to 5 s for the root to exit), then killing the whole process tree and waiting up
    /// to 5 s for the root. The caller has marked the session as stopping.
    /// </summary>
    private async Task<StopOutcome> CloseAndKillAsync(Session session)
    {
        if (session.Process is not { } process)
        {
            return new StopOutcome(false, "none");
        }

        var hwnd = session.Hwnd;
        if (hwnd == 0 || !_postClose(hwnd))
        {
            process.CloseMainWindow();
        }

        var graceful = false;
        using (var grace = new CancellationTokenSource(GracefulCloseTimeout, _time))
        {
            try
            {
                await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
                graceful = true;
            }
            catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // The window did not close in 5 s or the process cannot be observed: the tree is killed, because the session is already
                // removed and the watcher silenced.
            }
        }

        if (graceful)
        {
            return new StopOutcome(true, "close");
        }

        await KillTreeAndWaitAsync(process).ConfigureAwait(false);
        return new StopOutcome(false, "kill");
    }

    /// <summary>Kills the whole tree of the root and waits up to 5 s for the root; the wait that runs out logs <c>processKillTimedOut</c> (warn).</summary>
    private async Task KillTreeAndWaitAsync(IBrowserProcess process)
    {
        process.KillTree();
        using var killed = new CancellationTokenSource(KillExitTimeout, _time);
        try
        {
            await process.WaitForExitAsync(killed.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            if (ex is OperationCanceledException)
            {
                _log.Warn(Src, "processKillTimedOut", new Dictionary<string, object?>
                {
                    ["pid"] = process.Id,
                    ["timeoutSeconds"] = KillExitTimeout.TotalSeconds,
                });
            }
        }
    }

    private void FailWith(StartApp command, string reason, IReadOnlyDictionary<string, object?>? extra = null)
    {
        var data = new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
            ["reason"] = reason,
        };
        if (extra is not null)
        {
            foreach (var (key, value) in extra)
            {
                data[key] = value;
            }
        }

        // Info, not warn: the Orchestrator loop logs the one `warn` of the attempt (`commandFailed {cmdId, errorCode}`), and this entry only carries
        // the diagnostics (ticket 10.4, AD-10).
        _log.Info(Src, "moonlightStartFailed", data);
        var code = reason switch
        {
            "clientNotFound" => ErrorCode.ClientNotFound,
            "windowTimeout" or "exitedBeforeWindow" => ErrorCode.WindowNotFound,
            _ => ErrorCode.Unexpected,
        };
        _post(new CommandFailed(command.CmdId, code));
    }

    private void Fail(Command command, Exception ex)
    {
        _log.Error(Src, "moonlightCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    private sealed class Session
    {
        public volatile IBrowserProcess? Process;

        /// <summary>The client was found running (ticket 10.7), not started by this instance.</summary>
        public bool Adopted;

        /// <summary>The client file the session was started with; <c>quit</c> uses the same one.</summary>
        public string? Exe;

        /// <summary>The game host of the entry, the argument of <c>quit</c>.</summary>
        public string? Host;

        /// <summary>Handle of the attached window for the graceful close; 0 while the window is not found yet.</summary>
        public long Hwnd;

        /// <summary>The session is being closed (Stop, restart or window timeout): the watcher does not report <see cref="ProcessExited"/>.</summary>
        public volatile bool Stopping;

        /// <summary>Closing was requested from outside (Stop or restart), not by the window timeout.</summary>
        public volatile bool StopRequested;

        /// <summary>The watcher reported this process's exit; read and set under the host's <c>_gate</c>.</summary>
        public bool ExitReported;
    }
}
