using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Native;

/// <summary>
/// Host of <c>native</c> apps (AD-4, AD-10, AD-11, ticket 10.1): starts the entry's <c>exe</c> with its <c>args</c>, finds the main window of
/// the process tree with the helper shared with the dev harness and the browser host (<see cref="WindowTreePicker"/>) and reports
/// <see cref="AppWindowAttached"/>; on <see cref="StopApp"/> it posts <c>WM_CLOSE</c> to the attached window, kills the tree after a grace
/// period and reports <see cref="ProcessExited"/>. <see cref="ProbeExisting"/> adopts a live process with the same absolute <c>exe</c> path and
/// stays silent without one; <see cref="RenewSession"/> and every <c>SendPage*</c> command stay silent (a native app has no page).
/// The host reports facts and never raises a window itself (AD-14, AD-15): the WindowManager does that after the Orchestrator's command.
/// Work runs on background tasks, so the port methods do not block the Orchestrator loop, and no exception crosses the port (AD-4).
/// <see cref="ProcessExited"/> is sent at most once per started or adopted process (DW-58, the rule of <c>DevHarnessHostPort</c>): a Stop after an exit
/// the watcher already reported logs <c>exitAlreadyReported</c> and sends only <see cref="CommandCompleted"/>. The <c>adopted</c> flag goes
/// to the <c>appWindowAttached</c> log entry, because the fact record is DW-191's.
/// </summary>
internal sealed class NativeAppHost : IAppHostPort
{
    /// <summary>Source of the host's log entries.</summary>
    public const string Src = "host";

    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan GracefulCloseTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan KillExitTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly ILog _log;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly IReadOnlyDictionary<string, NativeApp> _apps;
    private readonly IWindowApi _windows;
    private readonly Func<IReadOnlyList<KeyValuePair<int, int>>> _processParents;
    private readonly Func<IReadOnlyList<KeyValuePair<int, string>>> _imagePaths;
    private readonly Func<global::System.Diagnostics.ProcessStartInfo, IBrowserProcess?> _startProcess;
    private readonly Func<int, IBrowserProcess?> _openProcess;
    private readonly Func<long, bool> _postClose;
    private readonly TimeProvider _time;
    private readonly object _gate = new();
    private readonly Dictionary<string, Session> _sessions = new(StringComparer.Ordinal);

    /// <summary>Apps whose exit the watcher reported and that got neither a Stop nor a new session since; under <see cref="_gate"/>.</summary>
    private readonly HashSet<string> _exitsReported = new(StringComparer.Ordinal);

    internal NativeAppHost(
        ILog log,
        Action<IOrchestratorMessage> post,
        IReadOnlyDictionary<string, NativeApp> apps,
        IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processParents,
        Func<IReadOnlyList<KeyValuePair<int, string>>> imagePaths,
        Func<global::System.Diagnostics.ProcessStartInfo, IBrowserProcess?> startProcess,
        Func<int, IBrowserProcess?> openProcess,
        Func<long, bool> postClose,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(processParents);
        ArgumentNullException.ThrowIfNull(imagePaths);
        ArgumentNullException.ThrowIfNull(startProcess);
        ArgumentNullException.ThrowIfNull(openProcess);
        ArgumentNullException.ThrowIfNull(postClose);
        ArgumentNullException.ThrowIfNull(time);

        _log = log;
        _post = post;
        _apps = apps;
        _windows = windows;
        _processParents = processParents;
        _imagePaths = imagePaths;
        _startProcess = startProcess;
        _openProcess = openProcess;
        _postClose = postClose;
        _time = time;
    }

    /// <summary>Starts the app and waits for its window in the background; the result comes back as an Event with the same <c>cmdId</c>.</summary>
    public void Start(StartApp command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => StartCoreAsync(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Closes the app in the background (<c>WM_CLOSE</c>, then the process tree) and confirms with <see cref="CommandCompleted"/>, preceded by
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
    /// Attaches a live window of the app (own session, or a process with the same absolute <c>exe</c> path, e.g. after a MediaStation restart) and
    /// reports <see cref="AppWindowAttached"/>; without one it stays silent. The search is slow, so it runs off the Orchestrator loop.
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
            _log.Error(Src, "nativeProbeFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
        }
    }

    /// <summary>A native app has no session to renew: silence is the right answer.</summary>
    public void Renew(RenewSession command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A native app has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendAction(SendPageAction command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A native app has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendBack(SendPageBack command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A native app has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
    public void SendPause(SendPagePause command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A native app has no page: it stays silent like <see cref="Renew"/>, and <see cref="StopApp"/> gets its deadline in the Orchestrator.</summary>
    public void SendPrepareClose(SendPagePrepareClose command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>A native app has no page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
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
                var graceful = await StopSessionAsync(session).ConfigureAwait(false);
                _log.Info(Src, "appStopped", new Dictionary<string, object?>
                {
                    ["appId"] = command.AppId,
                    ["cmdId"] = command.CmdId,
                    ["graceful"] = graceful,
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

            // Without an absolute path there is nothing to compare an image path with, so the host cannot tell whose process it is.
            if (!_apps.TryGetValue(command.AppId, out var entry) || !TryFullPath(entry.Exe, out var exePath) || !Path.IsPathFullyQualified(entry.Exe))
            {
                return;
            }

            var parents = _processParents();
            foreach (var pid in MatchingRoots(_imagePaths(), parents, exePath))
            {
                if (WindowTreePicker.FindInTree(_windows.EnumerateTopLevel(), parents, pid, windowClass: null) is not { } window
                    || _openProcess(pid) is not { } process)
                {
                    continue;
                }

                var adopted = new Session { Process = process, Hwnd = window.Hwnd };
                lock (_gate)
                {
                    if (_sessions.ContainsKey(command.AppId))
                    {
                        return;
                    }

                    // A new session process: an old exit report must not silence its ProcessExited.
                    _exitsReported.Remove(command.AppId);
                    _sessions[command.AppId] = adopted;
                }

                LogAttached(command.AppId, window, pid, adopted: true);
                _post(new AppWindowAttached(command.AppId, window.Hwnd, pid));
                WatchExit(command.AppId, adopted, process);
                return;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "nativeProbeFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
        }
    }

    /// <summary>
    /// Roots of the live processes whose image path equals <paramref name="exePath"/> (case-insensitive): the matching pids whose parent is not
    /// a match itself, in pid order. An app with helper processes of one image (Plex, the packaged Notepad) is adopted by its root.
    /// </summary>
    internal static IReadOnlyList<int> MatchingRoots(
        IEnumerable<KeyValuePair<int, string>> imagePaths,
        IEnumerable<KeyValuePair<int, int>> parentOf,
        string exePath)
    {
        var matching = new HashSet<int>();
        foreach (var (pid, path) in imagePaths)
        {
            if (TryFullPath(path, out var full) && string.Equals(full, exePath, StringComparison.OrdinalIgnoreCase))
            {
                matching.Add(pid);
            }
        }

        var parents = new Dictionary<int, int>();
        foreach (var (pid, parent) in parentOf)
        {
            parents[pid] = parent;
        }

        return matching.Where(pid => !parents.TryGetValue(pid, out var parent) || !matching.Contains(parent)).Order().ToList();
    }

    private static bool TryFullPath(string path, out string full)
    {
        full = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            full = Path.GetFullPath(path);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private async Task StartCoreAsync(StartApp command)
    {
        try
        {
            if (!_apps.TryGetValue(command.AppId, out var app))
            {
                FailWith(command, "unknownApp");
                return;
            }

            // The session is registered before the process starts, so a Stop from the gap is not lost; a second start of the same app
            // first closes the previous session instead of orphaning it.
            var session = new Session();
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

            var info = new global::System.Diagnostics.ProcessStartInfo(app.Exe) { UseShellExecute = false };
            var args = app.Args ?? [];
            foreach (var arg in args)
            {
                info.ArgumentList.Add(arg);
            }

            var directory = Path.GetDirectoryName(app.Exe);
            if (!string.IsNullOrEmpty(directory) && Path.IsPathRooted(directory))
            {
                info.WorkingDirectory = directory;
            }

            IBrowserProcess? started = null;
            try
            {
                started = _startProcess(info);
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
                FailWith(command, "processStartFailed");
                return;
            }

            session.Process = started;

            _log.Info(Src, "appLaunch", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["commandLine"] = $"\"{app.Exe}\" {string.Join(' ', args)}",
                ["args"] = args,
                ["workingDirectory"] = info.WorkingDirectory,
                ["pid"] = started.Id,
            });

            var window = session.Stopping ? null : WaitForWindow(session, started);
            if (window is null || session.Stopping)
            {
                // Only our own session is removed (by reference): a newer start may have written the next one already.
                Unregister(app.Id, session);
                var stoppedFromOutside = session.StopRequested;
                var exitedEarly = started.HasExited;
                session.Stopping = true;
                started.KillTree();
                FailWith(command, stoppedFromOutside ? "stoppedDuringStart" : exitedEarly ? "exitedBeforeWindow" : "windowTimeout");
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
                _log.Error(Src, "nativeWatchFailed", ex, new Dictionary<string, object?> { ["appId"] = appId });
            }
        });
    }

    /// <summary>Waits for the app window in the process tree; the process exiting or the session being stopped ends the wait at once.</summary>
    private WindowInfo? WaitForWindow(Session session, IBrowserProcess process)
    {
        var start = _time.GetTimestamp();
        return WindowWait.FindWindow(
            () => FindWindow(process.Id),
            () => process.HasExited,
            () => session.Stopping,
            () => Task.Delay(PollInterval, _time).GetAwaiter().GetResult(),
            () => _time.GetElapsedTime(start),
            WindowTimeout);
    }

    private WindowInfo? FindWindow(int rootPid) =>
        WindowTreePicker.FindInTree(_windows.EnumerateTopLevel(), _processParents(), rootPid, windowClass: null);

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

    /// <summary>
    /// Graceful close (<c>WM_CLOSE</c> to the attached window, up to 5 s for the root to exit), then killing the whole process tree and waiting up
    /// to 5 s for the root. Returns whether the root exited on its own.
    /// </summary>
    private async Task<bool> StopSessionAsync(Session session)
    {
        // Under `_gate`, because the watcher decides on the report in a section under the same lock: after this point it stays silent.
        lock (_gate)
        {
            session.Stopping = true;
            session.StopRequested = true;
        }

        if (session.Process is not { } process)
        {
            return false;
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
            return true;
        }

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

        return false;
    }

    private void FailWith(StartApp command, string reason)
    {
        _log.Warn(Src, "nativeStartFailed", new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
            ["reason"] = reason,
        });
        _post(new CommandFailed(command.CmdId, reason is "windowTimeout" or "exitedBeforeWindow" ? ErrorCode.WindowNotFound : ErrorCode.Unexpected));
    }

    private void Fail(Command command, Exception ex)
    {
        _log.Error(Src, "nativeCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    private sealed class Session
    {
        public volatile IBrowserProcess? Process;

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
