using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaStation.App.Platform.System;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.App.Hosts.Moonlight;

/// <summary>
/// Production host of <c>moonlight</c> apps (AD-4, AD-5, AD-11, ticket 10.3): starts
/// <c>Moonlight.exe stream &lt;host&gt; &lt;app&gt; --display-mode borderless --mute-on-focus-loss</c> from the entry, finds the stream window
/// (class <see cref="MoonlightCli.StreamWindowClass"/>) in the process tree and reports <see cref="AppWindowAttached"/>, and on
/// <see cref="StopApp"/> of a live session with a window runs <c>Moonlight.exe quit &lt;host&gt;</c> (AD-10). The wait that follows ends on the first of
/// three signals (ticket 10.13, DW-309): the client exits, the host answers <c>quit</c>, or the stream window is gone (a root still alive after
/// <see cref="QuitSettleTimeout"/> is killed). Only when none comes within <see cref="QuitTimeout"/> the host posts <c>WM_CLOSE</c> to the window and kills
/// the tree after a grace period. It then reports <see cref="ProcessExited"/> right after the client's exit (ticket 10.6; the "Closing" badge goes away
/// with it, DW-266). A failed <c>quit</c> gives one <c>moonlightQuitFailed</c> warning and does not shorten the wait. A stop without a window, a restart
/// and a stop without a session go straight to the <c>WM_CLOSE</c> and kill path. A <c>stoppingTimeout</c> shorter than
/// <see cref="StopBudget"/> shrinks every limit of the stop in proportion (DW-385). A client that is already dead at the stop gives stage <c>none</c> (DW-389).
/// The Qt connection window that shows first is not the app window (DW-47, bug 5.8), so the class is explicit. It never switches the monitor mode (S11).
/// <see cref="RenewSession"/> and every <c>SendPage*</c> command stay silent (the stream has no page). <see cref="ProbeExisting"/> re-reports the
/// own live window and, without a session, adopts a live client left by a previous MediaStation instance (ticket 10.7, AD-10): the process whose image
/// is the resolved client and whose command line is <c>stream &lt;host&gt; &lt;app&gt;</c> of the entry, with a visible <c>SDL_app</c> window of its own
/// in its tree; it is reported as <see cref="AppWindowAttached"/> and logged with <c>adopted: true</c>, and the Orchestrator decides the state and the
/// audio rule. The probe leaves a client without that window (the session ended on the host side) and a client with another command line; the next
/// <see cref="StartApp"/> of any entry closes them with no <c>quit</c> before it starts, so only one client runs (ticket 3.12, AD-30). The game session
/// adopts the client of a <c>stream &lt;uuid&gt; &lt;game&gt;</c> line of a game that the probe names. A <see cref="StartApp"/>
/// does the same search before it starts a process, so an OK that comes before the probe does not start a second <c>stream</c>. The exit of MediaStation
/// never stops the client (AD-17: no job object, no stop on exit). The host reports facts and never raises a window itself
/// (AD-14, AD-15). Work runs on background tasks, so the port methods do not block the Orchestrator loop, and no exception crosses the port (AD-4).
/// <see cref="ProcessExited"/> is sent at most once per started process (DW-58, the rule of the shared base <see cref="ProcessAppHost{TSession}"/>): a Stop after an exit the watcher
/// already reported logs <c>exitAlreadyReported</c> and sends only <see cref="CommandCompleted"/>. The <c>adopted</c> flag goes to the
/// <c>appWindowAttached</c> log entry and to <see cref="AppWindowAttached.Adopted"/> (a start by this instance is <c>false</c>, a taken-over client <c>true</c>).
/// A start that cannot succeed ends in <see cref="CommandFailed"/> with <see cref="ErrorCode.ClientNotFound"/> (no client file) or
/// <see cref="ErrorCode.WindowNotFound"/> (no stream window within the window timeout, which stays below the <c>Starting</c> deadline); the host
/// logs the diagnostics as <c>moonlightStartFailed</c> at info, and the Orchestrator loop's <c>commandFailed</c> is the one warning of the attempt (ticket 10.4).
/// For <see cref="ErrorCode.WindowNotFound"/> the cause is posted first and the client's log is read after it, so a slow log cannot lose against the
/// deadline; the entry carries <c>diagnosticsMs</c> (DW-304, DW-305).
/// <para>
/// A client that survives a stop is kept: the stop fails, <see cref="ProcessExited"/> waits for the real end, and a start that cannot close it fails with
/// the reason <c>previousStillRuns</c> and runs no second client (ticket 2.12).
/// </para>
/// <para>
/// App mode (backlog-30, AD-5, AD-10, AD-11, AD-15): an entry with no <c>host</c> and no <c>app</c> runs <c>Moonlight.exe</c> with no arguments, and the user picks the
/// host and the app in Moonlight. The window is the SDL stream window, else the Qt main window (<see cref="MoonlightCli.PickAppWindow"/>); a start succeeds on the
/// Qt window, and a start without any window fails with <c>failedStage: noWindow</c>. An observer reports a change of that window as a new
/// <see cref="AppWindowAttached"/> of the same process (<see cref="ObserveWindowAsync"/>). The stop has no <c>quit</c> (the host is unknown, and the session on the host stays):
/// <c>WM_CLOSE</c> to the Qt main window, then a kill of the tree. <see cref="ProcessExited"/> carries the exit code of the client, so the Orchestrator can tell
/// a normal end (0) from a failure. A client with no arguments is adopted like a stream client.
/// </para>
/// <para>
/// The game session (ticket 3.6, AD-30): the entry with <see cref="MoonlightApp.IsSession"/> runs <c>stream</c> like a stream entry, and its stop has no
/// <c>quit</c>: <c>WM_CLOSE</c> to the stream window, else the Qt main window, then a kill of the tree. <see cref="ProcessExited"/> carries the exit code.
/// The observer reports another stream window of the tree as a change of window, and <see cref="StreamWindowLost"/> once when there is none for
/// <see cref="StreamWindowLostAfter"/> while the process lives. No log entry carries the title of the game or a line of the client's log.
/// </para>
/// <para>
/// "End the game" (ticket 3.7, AD-30): <see cref="QuitGame"/> runs <c>Moonlight.exe quit &lt;host&gt;</c> apart from any session and answers exactly one
/// <see cref="GameQuitEnded"/> with the exit code, or <c>null</c> when <c>quit</c> did not start, failed or was killed after <see cref="QuitTimeout"/>.
/// It reads no log of the client. A visible Qt window of each <c>quit</c>, also of the one in a stop, goes out once as <see cref="QuitWindowShown"/>
/// (DW-307); the host moves no window.
/// </para>
/// </summary>
internal sealed class MoonlightHost : ProcessAppHost<MoonlightHost.Session>
{
    /// <summary>Source of the host's log entries.</summary>
    public const string Src = HostSource;

    /// <summary>How long the client gets to end after <c>quit</c>; a constant of the host, not a setting, like the 3 s <c>prepareClose</c> of AD-14.</summary>
    internal static readonly TimeSpan QuitTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long the client gets to end by itself once its stream window is gone (ticket 10.13, DW-309). The real client keeps its Qt
    /// "connection terminated" window alive after the host cancelled the session, so it is killed after this grace. It stays below
    /// <see cref="GracefulCloseTimeout"/>, so a window that disappears just before the limit still ends the stop inside <see cref="StopBudget"/>.
    /// </summary>
    internal static readonly TimeSpan QuitSettleTimeout = TimeSpan.FromSeconds(3);

    internal static readonly TimeSpan GracefulCloseTimeout = HostTimes.GracefulClose;

    /// <summary>How long the stream window of the game session is gone before <see cref="StreamWindowLost"/> (AD-30).</summary>
    internal static readonly TimeSpan StreamWindowLostAfter = TimeSpan.FromSeconds(3);

    /// <summary>The place of the title of the game in the log of the launch of the session.</summary>
    internal const string RedactedGame = "<game>";

    /// <summary>
    /// The full budget of one stop: <c>quit</c> limit, <c>WM_CLOSE</c> grace and the wait after the kill. With less time left before the
    /// <c>Stopping</c> deadline (a short <c>stoppingTimeout</c>; the default is 45 s) each limit shrinks in proportion (DW-385).
    /// </summary>
    internal static TimeSpan StopBudget => QuitTimeout + GracefulCloseTimeout + HostTimes.KillExit;

    // The moonlight entries of the registry (AD-25); SetRegistry replaces the whole map in one reference.
    private volatile IReadOnlyDictionary<string, MoonlightApp> _apps = new Dictionary<string, MoonlightApp>(StringComparer.Ordinal);
    private readonly Func<string?> _configuredExe;
    private readonly string _programFiles;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<IEnumerable<string>> _environmentNames;
    private readonly Func<ProcessStartInfo, IHostProcess?> _startProcess;
    private readonly Func<IReadOnlyList<ProcessCommandLine>> _processes;
    private readonly Func<DateTimeOffset, IReadOnlyList<string>> _clientLogLines;
    private readonly Func<DateTimeOffset, IReadOnlyList<string>> _quitLogLines;

    internal MoonlightHost(
        ILog log,
        Action<IOrchestratorMessage> post,
        IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processParents,
        Func<string?> configuredExe,
        string programFiles,
        Func<string, bool> fileExists,
        Func<IEnumerable<string>> environmentNames,
        Func<ProcessStartInfo, IHostProcess?> startProcess,
        Func<IReadOnlyList<ProcessCommandLine>> processes,
        Func<int, IHostProcess?> openProcess,
        Func<long, bool> postClose,
        Func<DateTimeOffset, IReadOnlyList<string>> clientLogLines,
        Func<DateTimeOffset, IReadOnlyList<string>> quitLogLines,
        TimeProvider time,
        TimeSpan windowTimeout,
        TimeSpan stoppingTimeout)
        : base(
            log,
            post,
            windows,
            processParents,
            openProcess,
            postClose,
            time,
            windowTimeout,
            stoppingTimeout,
            new HostEntryNames("moonlightProbeFailed", "moonlightWatchFailed", "moonlightCommandFailed", "moonlightAdoptionSearchFailed"))
    {
        ArgumentNullException.ThrowIfNull(configuredExe);
        ArgumentException.ThrowIfNullOrWhiteSpace(programFiles);
        ArgumentNullException.ThrowIfNull(fileExists);
        ArgumentNullException.ThrowIfNull(environmentNames);
        ArgumentNullException.ThrowIfNull(startProcess);
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentNullException.ThrowIfNull(clientLogLines);
        ArgumentNullException.ThrowIfNull(quitLogLines);

        _configuredExe = configuredExe;
        _programFiles = programFiles;
        _fileExists = fileExists;
        _environmentNames = environmentNames;
        _startProcess = startProcess;
        _processes = processes;
        _clientLogLines = clientLogLines;
        _quitLogLines = quitLogLines;
    }

    /// <summary>The Moonlight session: the client file it was started with and the game host of the entry.</summary>
    internal sealed class Session : HostSession
    {
        /// <summary>The client file the session was started with; <c>quit</c> uses the same one.</summary>
        public string? Exe;

        /// <summary>The game host of the entry, the argument of <c>quit</c>; <c>null</c> in app mode.</summary>
        public string? Host;

        /// <summary>The entry is in app mode (AD-11): the client runs with no arguments, the stop has no <c>quit</c>, the host observes the window (AD-15).</summary>
        public bool AppMode;

        /// <summary>The entry is the game session (AD-30): the stop has no <c>quit</c>, the host observes the stream window.</summary>
        public bool IsSession;

        /// <summary>The game of an adopted session (AD-30); <c>null</c> for a session that this instance started.</summary>
        public AttachedGame? Game;

        /// <summary>The title of the game of the session, to compare the target of a next start; it is in no log (AD-29).</summary>
        public string? Title;

        /// <summary>The last stop of the session had <see cref="StopApp.Disconnect"/>: the close goes as for the game session.</summary>
        public volatile bool Disconnect;

        /// <summary>Which window the last close of the session targeted: <c>qt</c> (the Qt main window) or <c>session</c> (the attached window); <c>null</c> before a close.</summary>
        public volatile string? CloseTargetKind;
    }

    public override void SetRegistry(SetAppRegistry command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _apps = command.Entries.OfType<MoonlightApp>().ToDictionary(app => app.Id, StringComparer.Ordinal);
    }

    /// <summary>The stream window, not the Qt connection window that shows first (DW-47, bug 5.8).</summary>
    protected override string? WindowClass => MoonlightCli.StreamWindowClass;

    /// <summary>Whether the entry of <paramref name="appId"/> is in app mode (AD-11).</summary>
    private bool IsAppMode(string appId) => _apps.TryGetValue(appId, out var app) && app.IsAppMode;

    /// <summary>The window of an entry in app mode is the SDL stream window, else the Qt main window (AD-15); a stream entry keeps the <c>SDL_app</c> class only.</summary>
    protected override WindowInfo? PickWindow(string appId, IEnumerable<WindowInfo> windows, ISet<int> tree) =>
        IsAppMode(appId) ? MoonlightCli.PickAppWindow(windows, tree) : base.PickWindow(appId, windows, tree);

    /// <summary>
    /// The close of an entry in app mode goes to the Qt main window of the tree, even a hidden one (AD-10): the attached window may be the SDL stream
    /// window, and closing only it would leave the client alive. Without a Qt window the attached window gets it. A stream entry closes the attached window.
    /// </summary>
    protected override long CloseTarget(Session session)
    {
        if ((session.AppMode || session.IsSession || session.Disconnect) && session.Process is { } process)
        {
            try
            {
                var tree = WindowTreePicker.Descendants(process.Id, _processParents());
                var windows = _windows.EnumerateTopLevel().ToList();

                // The session closes its stream window while it has one (AD-30); without it the Qt window, which may show an error, gets the close.
                // A stream client that another client replaces is closed the same way.
                if (!session.AppMode && StreamWindowOf(windows, tree) is { } stream)
                {
                    session.CloseTargetKind = "session";
                    return stream.Hwnd;
                }

                if (MoonlightCli.FindQtMainWindow(windows, tree) is { } qt)
                {
                    session.CloseTargetKind = "qt";
                    return qt.Hwnd;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The windows cannot be read: the attached window gets the close, as in stream mode.
            }
        }

        session.CloseTargetKind = "session";
        return session.Hwnd;
    }

    /// <summary>
    /// The exit code goes into <see cref="ProcessExited"/> for an entry in app mode (AD-10) and for the game session, whose log keeps it (AD-30); a
    /// stream entry leaves the field empty.
    /// </summary>
    protected override int? ExitCodeOf(Session session, IHostProcess process)
    {
        if (!session.AppMode && !session.IsSession)
        {
            return null;
        }

        try
        {
            return process.ExitCode;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    protected override void OnSessionWatched(string appId, Session session, IHostProcess process)
    {
        if (session.AppMode || session.IsSession)
        {
            _ = Task.Run(() => ObserveWindowAsync(appId, session, process));
        }
    }

    // The stream window of the tree that a user sees: visible (a minimized one is visible), without an owner.
    private static WindowInfo? StreamWindowOf(IEnumerable<WindowInfo> windows, ISet<int> tree) =>
        windows.FirstOrDefault(w => tree.Contains(w.Pid) && w.Visible && !w.HasOwner
            && string.Equals(w.ClassName, MoonlightCli.StreamWindowClass, StringComparison.Ordinal));

    /// <summary>
    /// The observer of the window of a session in app mode (AD-15, "Zmiana okna"): every <see cref="HostTimes.Poll"/> it reads the windows of the tree and
    /// applies <see cref="MoonlightCli.PickAppWindow"/>. A pick that is not the session's window in two reads in a row (the same one) is reported as a new
    /// <see cref="AppWindowAttached"/> with the same root and <c>adopted</c> flag (the Qt list of hosts and the SDL stream window swap while a stream starts and
    /// ends). No pick reports nothing. It ends with the exit of the process and when the session is marked <see cref="HostSession.Stopping"/>, which every path that
    /// removes or replaces a session does (a stop, a restart, a failed start); the report itself is checked under the gate against the current session and
    /// <see cref="HostSession.ExitReported"/> (<see cref="ProcessAppHost{TSession}.TryReportWindowChange"/>). A read that fails is one <c>info</c> entry and the next poll tries again.
    /// For the game session only a stream window counts (<see cref="StreamWindowOf"/>), and no window for <see cref="StreamWindowLostAfter"/> gives one
    /// <see cref="StreamWindowLost"/> and ends the observer (AD-30).
    /// </summary>
    private async Task ObserveWindowAsync(string appId, Session session, IHostProcess process)
    {
        long candidate = 0;
        var readFailing = false;
        long? missingSince = null;
        try
        {
            while (true)
            {
                if (await WaitForRootExitAsync(process, HostTimes.Poll).ConfigureAwait(false) || session.Stopping)
                {
                    return;
                }

                WindowInfo? pick;
                try
                {
                    var tree = WindowTreePicker.Descendants(process.Id, _processParents());
                    pick = session.IsSession ? StreamWindowOf(_windows.EnumerateTopLevel(), tree) : MoonlightCli.PickAppWindow(_windows.EnumerateTopLevel(), tree);
                    readFailing = false;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    if (!readFailing)
                    {
                        _log.Info(Src, "moonlightWindowReadFailed", new Dictionary<string, object?> { ["appId"] = appId, ["error"] = ex.GetType().Name });
                    }

                    readFailing = true;
                    candidate = 0;
                    missingSince = null;
                    continue;
                }

                if (session.IsSession)
                {
                    if (pick is not null)
                    {
                        missingSince = null;
                    }
                    else if (missingSince is not { } since)
                    {
                        missingSince = _time.GetTimestamp();
                    }
                    else if (_time.GetElapsedTime(since) >= StreamWindowLostAfter)
                    {
                        if (TryPostSessionFact(appId, session, new StreamWindowLost(appId)))
                        {
                            _log.Info(Src, "moonlightStreamWindowLost", new Dictionary<string, object?> { ["appId"] = appId, ["rootPid"] = process.Id });
                        }

                        return;
                    }
                }

                if (pick is null || pick.Hwnd == session.Hwnd)
                {
                    candidate = 0;
                    continue;
                }

                if (pick.Hwnd != candidate)
                {
                    candidate = pick.Hwnd;
                    continue;
                }

                candidate = 0;
                if (TryReportWindowChange(appId, session, process.Id, pick) is { } previous)
                {
                    _log.Info(Src, "moonlightWindowChanged", new Dictionary<string, object?>
                    {
                        ["appId"] = appId,
                        ["hwnd"] = pick.Hwnd,
                        ["class"] = pick.ClassName,
                        ["previousHwnd"] = previous,
                        ["rootPid"] = process.Id,
                    });
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The root cannot be observed: the exit watcher decides about the session.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "moonlightWatchFailed", ex, new Dictionary<string, object?> { ["appId"] = appId });
        }
    }

    public override void QuitGame(QuitGame command)
    {
        ArgumentNullException.ThrowIfNull(command);

        try
        {
            _ = Task.Run(() => QuitGameAsync(command));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogQuitFailed(command.AppId, command.CmdId, "error", ex.GetType().Name);
            _post(new GameQuitEnded(command.CmdId, null));
        }
    }

    // `quit` of "End the game": it ends by itself or at the deadline, because the Orchestrator needs its real code. No log entry has its arguments.
    private async Task QuitGameAsync(QuitGame command)
    {
        IHostProcess? quit = null;
        int? exitCode = null;
        try
        {
            if (MoonlightCli.ResolveExecutable(_configuredExe(), _programFiles, _fileExists) is not { } exe)
            {
                LogQuitFailed(command.AppId, command.CmdId, "clientNotFound");
                return;
            }

            var clock = _time.GetTimestamp();
            quit = _startProcess(QuitStartInfo(MoonlightCli.BuildQuitLaunch(exe, command.Host, _environmentNames())));
            if (quit is null)
            {
                LogQuitFailed(command.AppId, command.CmdId, "startFailed");
                return;
            }

            _log.Info(Src, "moonlightQuit", new Dictionary<string, object?> { ["appId"] = command.AppId, ["cmdId"] = command.CmdId, ["pid"] = quit.Id });
            var windows = new HashSet<long>();
            while (!await WaitForRootExitAsync(quit, HostTimes.Poll).ConfigureAwait(false))
            {
                ReportQuitWindow(quit, windows);
                if (_time.GetElapsedTime(clock) >= QuitTimeout)
                {
                    _log.Info(Src, "moonlightQuitTimedOut", new Dictionary<string, object?>
                    {
                        ["appId"] = command.AppId,
                        ["cmdId"] = command.CmdId,
                        ["timeoutSeconds"] = QuitTimeout.TotalSeconds,
                    });
                    return;
                }
            }

            exitCode = quit.ExitCode;
            _log.Info(Src, "moonlightQuitEnded", new Dictionary<string, object?>
            {
                ["appId"] = command.AppId,
                ["cmdId"] = command.CmdId,
                ["pid"] = quit.Id,
                ["exitCode"] = exitCode,
                ["durationMs"] = (long)_time.GetElapsedTime(clock).TotalMilliseconds,
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The message of a failed start can hold the command line, so only the type goes to the log.
            LogQuitFailed(command.AppId, command.CmdId, "error", ex.GetType().Name);
        }
        finally
        {
            // The one answer, also after an exception. A `quit` that still runs would end the game of the next start.
            KillQuit(quit);
            quit?.Dispose();
            _post(new GameQuitEnded(command.CmdId, exitCode));
        }
    }

    private void LogQuitFailed(string appId, long cmdId, string reason, string? error = null)
    {
        var data = new Dictionary<string, object?> { ["appId"] = appId, ["cmdId"] = cmdId, ["reason"] = reason };
        if (error is not null)
        {
            data["error"] = error;
        }

        _log.Warn(Src, "moonlightQuitFailed", data);
    }

    // DW-307: the Qt window of `quit` covers MediaStation. Each visible one is reported once; the Orchestrator decides what happens to it.
    private void ReportQuitWindow(IHostProcess quit, HashSet<long> reported)
    {
        try
        {
            var tree = WindowTreePicker.Descendants(quit.Id, _processParents());
            if (MoonlightCli.FindQtMainWindow(_windows.EnumerateTopLevel(), tree) is { Visible: true } window && reported.Add(window.Hwnd))
            {
                _log.Info(Src, "moonlightQuitWindow", new Dictionary<string, object?> { ["hwnd"] = window.Hwnd, ["pid"] = quit.Id });
                _post(new QuitWindowShown(window.Hwnd));
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The windows cannot be read now: the next poll tries again.
        }
    }

    protected override async Task<IReadOnlyDictionary<string, object?>> StopSessionAsync(Session session, StopApp command, Func<TimeSpan> left)
    {
        session.Disconnect = command.Disconnect;
        if (session.AppMode || session.IsSession || command.Disconnect)
        {
            // No `quit` (AD-10, AD-30): in app mode MediaStation does not know the host, the session of a game only disconnects, and so does a client that
            // another one replaces. The game on the host stays. `WM_CLOSE`, then a kill. A root that is already dead was closed by nobody (DW-389).
            var closed = session.Process is { HasExited: true }
                ? new StopOutcome(true, "none")
                : await CloseAndKillAsync(session, left).ConfigureAwait(false);
            return new Dictionary<string, object?>
            {
                ["graceful"] = closed.Graceful,
                ["stage"] = closed.Stage,
                ["closeTarget"] = session.CloseTargetKind ?? "session",
            };
        }

        var outcome = await StopSessionWithQuitAsync(session, command, left).ConfigureAwait(false);
        return new Dictionary<string, object?>
        {
            ["graceful"] = outcome.Graceful,
            ["stage"] = outcome.Stage,
        };
    }

    protected override void ProbeCore(ProbeExisting command)
    {
        // Own session: the base re-reports its window.
        if (ProbeOwnSession(command))
        {
            return;
        }

        // No session: a client left by the previous MediaStation instance may still stream (ticket 10.7). Without the client file or an
        // entry there is nothing to compare an image path with.
        if (!_apps.TryGetValue(command.AppId, out var app)
            || MoonlightCli.ResolveExecutable(_configuredExe(), _programFiles, _fileExists) is not { } exe)
        {
            return;
        }

        if (app.IsSession)
        {
            AdoptGame(app, exe, command.Games);
            return;
        }

        TryAdopt(app, exe, _processes(), _processParents(), "probe", reported: null);
    }

    /// <summary>
    /// The client of the game session of a previous MediaStation instance (AD-30): a <c>stream &lt;uuid&gt; &lt;game&gt;</c> line of a game of
    /// <paramref name="games"/>, the whole title, with a stream window. A line that a stream entry of the registry has is the client of that entry.
    /// </summary>
    private void AdoptGame(MoonlightApp app, string exe, IReadOnlyList<ProbeGame> games)
    {
        if (games.Count == 0)
        {
            return;
        }

        var parents = _processParents();
        var entries = _apps.Values.Where(entry => entry is { IsSession: false, Host: not null, App: not null }).ToList();
        var found = new Dictionary<int, ProbeGame>();
        foreach (var process in MoonlightCli.ClientsOf(_processes(), exe))
        {
            if (!entries.Any(entry => MoonlightCli.IsStreamOf(process.CommandLine, entry.Host!, entry.App!))
                && games.FirstOrDefault(game => MoonlightCli.IsStreamOf(process.CommandLine, game.Uuid, game.Title)) is { } game)
            {
                found[process.Pid] = game;
            }
        }

        foreach (var pid in ProcessRoots.Topmost(found.Keys.ToHashSet(), parents))
        {
            var game = found[pid];
            Func<Session> create = () => new Session
            {
                Exe = exe,
                Host = game.Uuid,
                IsSession = true,
                Game = new AttachedGame(game.HostId, game.GameId),
                Title = game.Title,
            };
            if (TryAdopt(app.Id, [pid], parents, "probe", create, reported: null))
            {
                return;
            }
        }
    }

    protected override AttachedGame? GameOf(Session session) => session.Game;

    /// <summary>An adopted session of the game is the client of the next start only when it streams the target of the entry (AD-30).</summary>
    protected override bool MayReport(StartApp command, Session session) =>
        !_apps.TryGetValue(command.AppId, out var app)
        || !app.IsSession
        || (string.Equals(session.Host, app.Host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(session.Title, app.App, StringComparison.OrdinalIgnoreCase));

    protected override async Task StartCoreAsync(StartApp command, long received)
    {
        try
        {
            if (!_apps.TryGetValue(command.AppId, out var app))
            {
                FailWith(command, "unknownApp", errorCode: ErrorCode.AppNotRegistered);
                return;
            }

            var configured = _configuredExe();
            if (MoonlightCli.ResolveExecutable(configured, _programFiles, _fileExists) is not { } exe)
            {
                // The folder of the program can hold the name of the Windows account, so the log has only where the path comes from.
                FailWith(command, "clientNotFound", new Dictionary<string, object?>
                {
                    ["programSource"] = configured is null ? "default" : "given",
                });
                return;
            }

            // One read of the processes serves the close of a client of no entry and the adoption; without it the start goes on (AD-30).
            IReadOnlyList<ProcessCommandLine>? processes = null;
            IReadOnlyList<KeyValuePair<int, int>> parents = [];
            try
            {
                processes = _processes();
                parents = _processParents();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                processes = null;
                LogSearchFailed(app.Id, ex);
            }

            if (processes is not null && await CloseForeignClientsAsync(app, exe, processes, parents, received).ConfigureAwait(false) is { } survivor)
            {
                FailWith(command, "previousStillRuns", new Dictionary<string, object?> { ["pid"] = survivor });
                return;
            }

            // A client that still streams this entry (left by a previous MediaStation instance) is reported, not started a second time.
            if (TryReportExisting(command, reported => processes is not null && TryAdopt(app, exe, processes, parents, "start", reported)))
            {
                return;
            }

            var launch = MoonlightCli.BuildLaunch(exe, app, _environmentNames());

            // The session is registered before the process starts, so a Stop from the gap is not lost; a second start of the same app
            // first closes the previous session instead of orphaning it.
            var session = new Session { Exe = exe, Host = app.Host, AppMode = app.IsAppMode, IsSession = app.IsSession };
            if (!await RegisterForStartAsync(app.Id, session, received).ConfigureAwait(false))
            {
                FailWith(command, "previousStillRuns");
                return;
            }

            var info = new ProcessStartInfo(exe) { UseShellExecute = false };
            foreach (var arg in launch.Args)
            {
                info.ArgumentList.Add(arg);
            }

            MoonlightCli.Apply(info, launch);

            IHostProcess? started = null;
            string? startError = null;
            try
            {
                started = _startProcess(info);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The text of the exception can hold the path of the program.
                startError = ex.GetType().Name;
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

            // The title of a game is in no log (AD-29); it is the third argument of `stream`.
            IReadOnlyList<string> logged = app.IsSession ? [.. launch.Args.Select((arg, index) => index == 2 ? RedactedGame : arg)] : launch.Args;
            _log.Info(Src, "appLaunch", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["commandLine"] = $"{Path.GetFileName(exe)} {string.Join(' ', logged)}".TrimEnd(),
                ["args"] = logged,
                ["removedEnvironment"] = launch.EnvironmentToRemove,
                ["pid"] = started.Id,
            });

            var window = FindStartedWindow(app.Id, session, started, received);

            // A Stop that came after the window was found takes the session, and the report then posts nothing (DW-320).
            if (window is null || !TryReportStarted(command, session, started, window))
            {
                FailStartedProcess(command, app, session, started);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    /// <summary>
    /// Finds a live client of the entry that has a stream window and no owner here, registers it as the session, posts the fact of its window and calls
    /// <paramref name="reported"/>, before the exit watcher starts. A candidate without a stream window or that cannot be opened is skipped with a <c>moonlightAdoptionSkipped</c> info entry; the first
    /// candidate in pid order that qualifies wins. Returns <c>false</c> when nothing was adopted, also when an app that got a session meanwhile
    /// keeps it (the first registration wins). Slow (WMI): off the Orchestrator loop.
    /// </summary>
    private bool TryAdopt(
        MoonlightApp app,
        string exe,
        IReadOnlyList<ProcessCommandLine> processes,
        IReadOnlyList<KeyValuePair<int, int>> parents,
        string trigger,
        global::System.Action? reported) =>
        TryAdopt(
            app.Id,
            AdoptionRootsOf(app, exe, processes, parents),
            parents,
            trigger,
            () => new Session { Exe = exe, Host = app.Host, AppMode = app.IsAppMode, IsSession = app.IsSession, Title = app.App },
            reported);

    private static IReadOnlyList<int> AdoptionRootsOf(
        MoonlightApp app,
        string exe,
        IReadOnlyList<ProcessCommandLine> processes,
        IReadOnlyList<KeyValuePair<int, int>> parents) =>
        app.IsAppMode
            ? MoonlightCli.AppModeAdoptionRoots(processes, parents, exe)
            : MoonlightCli.AdoptionRoots(processes, parents, exe, app.Host!, app.App!);

    /// <summary>
    /// Closes every client that no entry has, before a start of <paramref name="app"/> (AD-30): a process of the client file that is no session of this
    /// host, that this start does not adopt and that is no <c>quit</c>, <c>list</c> or <c>pair</c>. <c>WM_CLOSE</c>, then a kill, within the time left
    /// for the window; never <c>quit</c>. Returns the pid of the first one that still runs after that, else <c>null</c>. A search that throws is logged
    /// and closes nothing.
    /// </summary>
    private async Task<int?> CloseForeignClientsAsync(
        MoonlightApp app,
        string exe,
        IReadOnlyList<ProcessCommandLine> processes,
        IReadOnlyList<KeyValuePair<int, int>> parents,
        long received)
    {
        List<(int Pid, string Line)> foreign;
        List<WindowInfo> windows = [];
        try
        {
            var clients = MoonlightCli.ClientsOf(processes, exe).ToDictionary(process => process.Pid, process => process.CommandLine);
            if (clients.Count == 0)
            {
                return null;
            }

            // The windows are read only when there is something to decide: a client that this start can adopt, or one to close. The session of the entry
            // is read before the processes of the sessions, so a probe that adopts between the two reads is in one of them.
            IReadOnlyList<int> candidates = CurrentSession(app.Id) is null ? AdoptionRootsOf(app, exe, processes, parents) : [];
            var kept = SessionProcessIds();
            if (candidates.Count > 0)
            {
                windows = _windows.EnumerateTopLevel().ToList();
                foreach (var pid in candidates)
                {
                    if (PickWindow(app.Id, windows, WindowTreePicker.Descendants(pid, parents)) is not null)
                    {
                        kept.Add(pid);
                        break;
                    }
                }
            }

            var own = kept.SelectMany(pid => WindowTreePicker.Descendants(pid, parents)).ToHashSet();
            foreign = [.. ProcessRoots.Topmost(clients.Keys.ToHashSet(), parents).Where(pid => !own.Contains(pid)).Select(pid => (pid, clients[pid]))];
            if (foreign.Count > 0 && candidates.Count == 0)
            {
                windows = _windows.EnumerateTopLevel().ToList();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSearchFailed(app.Id, ex);
            return null;
        }

        foreach (var (pid, line) in foreign)
        {
            // A probe can adopt a client after the reads above, also during the close of the one before. That client is a session now: the Orchestrator
            // decides about it, and a kill here would report its end as the end of that session.
            using var process = SessionProcessIds().Contains(pid) ? null : OpenCandidate(pid);
            if (process is null)
            {
                continue;
            }

            var tree = WindowTreePicker.Descendants(pid, parents);
            var stream = StreamWindowOf(windows, tree);
            var withoutWindow = MoonlightCli.IsStreamLine(line)
                ? stream is null
                : app.IsAppMode && MoonlightCli.IsAppModeCommandLine(line) && MoonlightCli.PickAppWindow(windows, tree) is null;
            TimeSpan Left() => _windowTimeout - _time.GetElapsedTime(received);
            var graceful = await ProcessTreeStop.CloseThenKillAsync(
                process,
                (stream ?? MoonlightCli.FindQtMainWindow(windows, tree))?.Hwnd ?? 0,
                _postClose,
                _time,
                _log,
                Src,
                HostStopBudget.Limit(HostTimes.GracefulClose, HostTimes.GracefulClose + HostTimes.KillExit, Left()),
                () => HostStopBudget.Limit(HostTimes.KillExit, HostTimes.KillExit, Left())).ConfigureAwait(false);

            // As after the close of a previous session: the rest of the start blocks in the wait for the window, so it leaves the timer thread.
            await Task.Yield();
            if (!process.HasExited)
            {
                return pid;
            }

            _log.Info(Src, "moonlightForeignClientClosed", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["pid"] = pid,
                ["reason"] = withoutWindow ? "noStreamWindow" : "unknownLine",
                ["graceful"] = graceful,
            });
        }

        return null;
    }

    protected override void OnAdoptionSkipped(string appId, int pid, string reason, string trigger)
    {
        _log.Info(Src, "moonlightAdoptionSkipped", new Dictionary<string, object?>
        {
            ["appId"] = appId,
            ["pid"] = pid,
            ["reason"] = reason == "noWindow" && !IsAppMode(appId) ? "noStreamWindow" : reason,
            ["trigger"] = trigger,
        });
    }

    /// <summary>
    /// The end of a start whose process got no reported window: the tree is killed and the start fails. A Stop or a newer start that took the session
    /// gives <c>stoppedDuringStart</c>. Otherwise the cause goes out right after the kill, and the slow reading of the client's log comes after it, so
    /// it cannot lose against the <c>Starting</c> deadline (DW-304, DW-305).
    /// </summary>
    private void FailStartedProcess(StartApp command, MoonlightApp app, Session session, IHostProcess started)
    {
        // Only our own session is removed (by reference): a newer start may have written the next one already.
        Unregister(app.Id, session);
        var stoppedFromOutside = session.StopRequested;
        var exitedEarly = started.HasExited;
        if (stoppedFromOutside)
        {
            session.Stopping = true;
            started.KillTree();
            FailWith(command, "stoppedDuringStart");
            return;
        }

        // The processes and the windows are read before the kill, because the tree's windows go with it.
        var clock = _time.GetTimestamp();
        var seen = ReadTreeAndWindows(started);
        var spent = _time.GetElapsedTime(clock);
        session.Stopping = true;
        started.KillTree();

        // A restart can start a new client as soon as the failure is out: only a log created up to here can be the one of this client.
        var failedAt = _time.GetUtcNow();
        _post(new CommandFailed(command.CmdId, ErrorCode.WindowNotFound));

        clock = _time.GetTimestamp();
        var diagnostics = seen is var (tree, windows) ? TimeoutDiagnostics(started.Id, app, tree, windows, failedAt) : null;
        LogStartFailed(command, exitedEarly ? "exitedBeforeWindow" : "windowTimeout", diagnostics, spent + _time.GetElapsedTime(clock));
    }

    /// <summary>The processes of the client's tree and the top-level windows, for the diagnostics of a failed start; <c>null</c> when they cannot be read.</summary>
    private (HashSet<int> Tree, List<WindowInfo> Windows)? ReadTreeAndWindows(IHostProcess process)
    {
        try
        {
            var tree = WindowTreePicker.Descendants(process.Id, _processParents());
            return (tree, _windows.EnumerateTopLevel().ToList());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogDiagnosticsFailed(process.Id, ex);
            return null;
        }
    }

    /// <summary>
    /// Why no stream window came up: the stage (<c>handshake</c> or <c>windowAttach</c>), the last warning lines of the client's log and the
    /// tree's windows (<c>hwnd/pid/class/visible/owner</c>, no titles). Only a log created up to <paramref name="failedAt"/> counts. A failure to read
    /// the log gives <c>null</c> and its own entry.
    /// </summary>
    private IReadOnlyDictionary<string, object?>? TimeoutDiagnostics(int pid, MoonlightApp app, HashSet<int> tree, List<WindowInfo> snapshot, DateTimeOffset failedAt)
    {
        try
        {
            // App mode has one failed stage: no window of the app at all (AD-15); the stream stages tell a Qt-only tree from an unselectable SDL window.
            // The session reads no line of the client's log, which can hold a title or an address (AD-29).
            var diagnostics = app.IsSession
                ? new Dictionary<string, object?> { ["failedStage"] = MoonlightCli.ClassifyStage(snapshot, tree, MoonlightCli.StreamWindowClass) }
                : app.IsAppMode
                ? new Dictionary<string, object?>
                {
                    ["failedStage"] = MoonlightCli.StageNoWindow,
                    ["moonlightLogHints"] = MoonlightCli.LogHints(_clientLogLines(failedAt)),
                }
                : MoonlightCli.TimeoutDiagnostics(snapshot, tree, MoonlightCli.StreamWindowClass, _clientLogLines(failedAt));
            var data = new Dictionary<string, object?>(diagnostics)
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
            LogDiagnosticsFailed(pid, ex);
            return null;
        }
    }

    private void LogDiagnosticsFailed(int pid, Exception ex) =>
        _log.Error(Src, "moonlightDiagnosticsFailed", ex, new Dictionary<string, object?> { ["pid"] = pid });

    /// <summary>
    /// Stop of a live session (AD-10, ticket 10.13): <c>Moonlight.exe quit &lt;host&gt;</c>, then the first of three signals ends the wait (DW-309).
    /// The root exits by itself: stage <c>quit</c>, graceful. The host answers <c>quit</c> (<c>status_code</c> 200 in the log of that <c>quit</c>):
    /// <c>quit</c> is killed at once, because the answer is all the session on the host needs from it, and the wait goes on. The stream window is
    /// gone for two polls in a row (the real client then shows only its Qt "connection terminated" window and stays alive): <c>quit</c> is killed
    /// when the answer comes or, at the latest, after <see cref="QuitSettleTimeout"/>, and a root that is still alive then is killed too, stage
    /// <c>quit</c>, not graceful. When none of them comes in <see cref="QuitTimeout"/> the close of <see cref="CloseAndKillAsync"/> decides (the safety net).
    /// Only a session with an attached window and a live root gets <c>quit</c>; a root that is already dead gives stage <c>none</c> (DW-389). Both
    /// limits shrink when <paramref name="left"/> is below <see cref="StopBudget"/> (DW-385).
    /// </summary>
    private async Task<StopOutcome> StopSessionWithQuitAsync(Session session, StopApp command, Func<TimeSpan> left)
    {
        if (session.Process is { HasExited: true })
        {
            // Nobody closed or killed it here, and no `quit` went out.
            return new StopOutcome(true, "none");
        }

        if (session.Process is not { } process || session.Hwnd == 0 || session.Exe is null || session.Host is null)
        {
            return await CloseAndKillAsync(session, left).ConfigureAwait(false);
        }

        var remaining = left();
        var quitLimit = HostStopBudget.Limit(QuitTimeout, StopBudget, remaining);
        var settleLimit = HostStopBudget.Limit(QuitSettleTimeout, StopBudget, remaining);
        var quitStartedAt = _time.GetUtcNow();
        var clock = _time.GetTimestamp();
        var quit = StartQuit(session, command);
        var quitWindows = new HashSet<long>();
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
                if (await WaitForRootExitAsync(process, HostTimes.Poll).ConfigureAwait(false))
                {
                    exited = true;
                    break;
                }

                if (quit is not null && IsAlive(quit))
                {
                    ReportQuitWindow(quit, quitWindows);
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

                // A window missing for one read gets one more look before the limit decides, so one that goes just before it is still seen. The clock
                // is read again here, because the read of the log above may have been slow (DW-385).
                if (windowGone)
                {
                    if (_time.GetElapsedTime(goneClock) >= settleLimit)
                    {
                        settled = true;
                        break;
                    }
                }
                else if (missingReads == 0 && _time.GetElapsedTime(clock) >= quitLimit)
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
            quit?.Dispose();
        }

        if (exited)
        {
            return new StopOutcome(true, "quit");
        }

        if (settled)
        {
            // The window is gone and the client stays (its Qt error window): the session on the host is over, so the leftover process is cleaned by pid.
            await KillTreeAndWaitAsync(process, () => HostStopBudget.Limit(HostTimes.KillExit, HostTimes.KillExit, left())).ConfigureAwait(false);
            return new StopOutcome(false, "quit");
        }

        if (timedOut)
        {
            _log.Info(Src, "moonlightQuitTimedOut", new Dictionary<string, object?>
            {
                ["appId"] = command.AppId,
                ["cmdId"] = command.CmdId,
                ["timeoutSeconds"] = quitLimit.TotalSeconds,
            });
        }

        return await CloseAndKillAsync(session, left).ConfigureAwait(false);
    }

    /// <summary>Waits up to <paramref name="span"/> for the root to exit; <c>true</c> when it did. A root that cannot be observed throws, as the exit wait does.</summary>
    private async Task<bool> WaitForRootExitAsync(IHostProcess process, TimeSpan span)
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
    private static bool IsAlive(IHostProcess? process)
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
    private IHostProcess? StartQuit(Session session, StopApp command)
    {
        try
        {
            var launch = MoonlightCli.BuildQuitLaunch(session.Exe!, session.Host!, _environmentNames());
            var info = QuitStartInfo(launch);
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

    private static ProcessStartInfo QuitStartInfo(MoonlightCli.MoonlightLaunch launch)
    {
        var info = new ProcessStartInfo(launch.Exe) { UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var arg in launch.Args)
        {
            info.ArgumentList.Add(arg);
        }

        MoonlightCli.Apply(info, launch);
        return info;
    }

    /// <summary>One warning without text when <c>quit</c> did not start or ended with a non-zero code; a <c>quit</c> that is still alive is not a failure.</summary>
    private void ReportQuitFailure(StopApp command, IHostProcess? quit)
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
    private static int? TryGetFailureExitCode(IHostProcess quit)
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

    private static void KillQuit(IHostProcess? quit)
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

    /// <summary>Kills the whole tree of the root and waits up to <paramref name="wait"/> for the root; the wait that runs out logs <c>processKillTimedOut</c> (warn).</summary>
    private Task KillTreeAndWaitAsync(IHostProcess process, Func<TimeSpan> wait) =>
        ProcessTreeStop.KillTreeAndWaitAsync(process, _time, _log, Src, wait);

    protected override void FailStoppedStart(StartApp command) => FailWith(command, "stoppedDuringStart");

    /// <summary>A start that fails without diagnostics: the entry, then the fact.</summary>
    private void FailWith(StartApp command, string reason, IReadOnlyDictionary<string, object?>? extra = null, ErrorCode? errorCode = null)
    {
        LogStartFailed(command, reason, extra, TimeSpan.Zero);
        _post(new CommandFailed(command.CmdId, errorCode ?? (reason == "clientNotFound" ? ErrorCode.ClientNotFound : ErrorCode.Unexpected)));
    }

    // Info, not warn: the Orchestrator loop logs the one `warn` of the attempt (`commandFailed {cmdId, errorCode}`), and this entry only carries
    // the diagnostics (ticket 10.4, AD-10). `diagnosticsMs` is the time their reading took, 0 without any (DW-305).
    private void LogStartFailed(StartApp command, string reason, IReadOnlyDictionary<string, object?>? extra, TimeSpan diagnostics)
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

        data["diagnosticsMs"] = (long)diagnostics.TotalMilliseconds;
        _log.Info(Src, "moonlightStartFailed", data);
    }
}
