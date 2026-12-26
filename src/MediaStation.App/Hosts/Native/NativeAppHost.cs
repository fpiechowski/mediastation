using System;
using System.Collections.Generic;
using System.ComponentModel;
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

namespace MediaStation.App.Hosts.Native;

/// <summary>
/// Host of <c>native</c> apps (AD-4, AD-10, AD-11, ticket 10.1): starts the entry's <c>exe</c> with its <c>args</c>, finds the main window of
/// the process tree with the helper shared with the Moonlight and browser hosts (<see cref="WindowTreePicker"/>) and reports
/// <see cref="AppWindowAttached"/>; on <see cref="StopApp"/> it posts <c>WM_CLOSE</c> to the attached window, kills the tree after a grace
/// period and reports <see cref="ProcessExited"/> with the exit code of the process. <see cref="ProbeExisting"/> adopts a live process of the file that
/// the entry's <c>exe</c> names (<see cref="NativeExe"/>, also a relative value) and stays silent without one; <see cref="RenewSession"/> and every <c>SendPage*</c> command stay silent (a native app has no page).
/// The host reports facts and never raises a window itself (AD-14, AD-15): the WindowManager does that after the Orchestrator's command.
/// Work runs on background tasks, so the port methods do not block the Orchestrator loop, and no exception crosses the port (AD-4).
/// The session code (registration, stop, exit watcher, adoption, the wait for the window) is the base <see cref="ProcessAppHost{TSession}"/> shared
/// with <c>MoonlightHost</c> (DW-319, ticket 11.20), so both hosts have the same hardening. <see cref="ProcessExited"/> is sent at most once per
/// started or adopted process (DW-58): a Stop after an exit the watcher already reported logs <c>exitAlreadyReported</c> and sends only
/// <see cref="CommandCompleted"/>. The <c>adopted</c> flag goes to the <c>appWindowAttached</c> log entry and to <see cref="AppWindowAttached.Adopted"/>
/// (a start by this instance is <c>false</c>, a found process <c>true</c>). Each fact of a window says whether the process that owns the window runs as
/// administrator (<see cref="AppWindowAttached.Elevated"/>, AD-26): Home does not work over such a program.
/// <para>
/// A <see cref="StartApp"/> first looks for a live process of the entry's <c>exe</c> (F1): the session an earlier probe adopted, or a process
/// found now, is reported as adopted and no second process starts (a single-instance app such as Plex would hand control to the orphaned one and
/// its root would exit before a window). The wait for the window counts from the arrival of the command and ends in time for
/// <see cref="ErrorCode.WindowNotFound"/> to come before the <c>Starting</c> deadline, with one last search of the window (F2, <see cref="HostWindow.Timeout"/>).
/// </para>
/// </summary>
internal sealed class NativeAppHost : ProcessAppHost<HostSession>
{
    /// <summary>Source of the host's log entries.</summary>
    public const string Src = HostSource;

    // Win32 codes of CreateProcess for a file that does not exist.
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;

    // The native entries of the registry (AD-25); SetRegistry replaces the whole map in one reference.
    private volatile IReadOnlyDictionary<string, NativeApp> _apps = new Dictionary<string, NativeApp>(StringComparer.Ordinal);
    private readonly Func<IReadOnlyList<KeyValuePair<int, string>>> _imagePaths;
    private readonly Func<global::System.Diagnostics.ProcessStartInfo, IHostProcess?> _startProcess;
    private readonly Func<string, string?> _findExe;
    private readonly Func<int, bool?> _readElevated;

    internal NativeAppHost(
        ILog log,
        Action<IOrchestratorMessage> post,
        IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processParents,
        Func<IReadOnlyList<KeyValuePair<int, string>>> imagePaths,
        Func<global::System.Diagnostics.ProcessStartInfo, IHostProcess?> startProcess,
        Func<int, IHostProcess?> openProcess,
        Func<long, bool> postClose,
        TimeProvider time,
        TimeSpan windowTimeout,
        Func<string, string?> findExe,
        Func<int, bool?> readElevated)
        : base(
            log,
            post,
            windows,
            processParents,
            openProcess,
            postClose,
            time,
            windowTimeout,
            new HostEntryNames("nativeProbeFailed", "nativeWatchFailed", "nativeCommandFailed", "nativeAdoptionSearchFailed"))
    {
        ArgumentNullException.ThrowIfNull(imagePaths);
        ArgumentNullException.ThrowIfNull(startProcess);
        ArgumentNullException.ThrowIfNull(findExe);
        ArgumentNullException.ThrowIfNull(readElevated);

        _imagePaths = imagePaths;
        _startProcess = startProcess;
        _findExe = findExe;
        _readElevated = readElevated;
    }

    public override void SetRegistry(SetAppRegistry command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _apps = command.Entries.OfType<NativeApp>().ToDictionary(app => app.Id, StringComparer.Ordinal);
    }

    protected override bool? ReadElevated(int pid) => _readElevated(pid);

    /// <summary>A native app's main window has any class.</summary>
    protected override string? WindowClass => null;

    /// <summary>The exit code goes into <see cref="ProcessExited"/>: code 0 after a window is a normal end (AD-31).</summary>
    protected override int? ExitCodeOf(HostSession session, IHostProcess process) => process.ExitCode;

    protected override async Task<IReadOnlyDictionary<string, object?>> StopSessionAsync(HostSession session, StopApp command)
    {
        MarkStopping(session);
        var outcome = await CloseAndKillAsync(session).ConfigureAwait(false);
        return new Dictionary<string, object?> { ["graceful"] = outcome.Graceful };
    }

    protected override void ProbeCore(ProbeExisting command)
    {
        // Own session: the base re-reports its window.
        if (ProbeOwnSession(command))
        {
            return;
        }

        if (!_apps.TryGetValue(command.AppId, out var entry) || !TryExePath(entry, out var exePath))
        {
            return;
        }

        TryAdopt(entry, exePath, "probe", reported: null);
    }

    /// <summary>
    /// The path the image of a live process of the entry has: the file that <c>exe</c> names (<see cref="NativeExe"/>), else the absolute path of the
    /// value. Without either there is nothing to compare an image path with, so the host cannot tell whose process it is, and it neither adopts nor looks
    /// for a live process at a start.
    /// </summary>
    private bool TryExePath(NativeApp entry, out string exePath)
    {
        if (_findExe(entry.Exe) is { } found)
        {
            exePath = found;
            return true;
        }

        exePath = string.Empty;
        return ProcessRoots.TryFullPath(entry.Exe, out exePath) && Path.IsPathFullyQualified(entry.Exe);
    }

    /// <summary>
    /// Adopts the first live process of the entry's <c>exe</c> that has a window and no owner here (<see cref="TryAdopt(string, IReadOnlyList{int}, IReadOnlyList{KeyValuePair{int, int}}, string, Func{HostSession}, Action{WindowInfo, int})"/>);
    /// a root without a window or that cannot be opened is skipped without an entry.
    /// </summary>
    private bool TryAdopt(NativeApp entry, string exePath, string trigger, global::System.Action? reported)
    {
        var parents = _processParents();
        var roots = MatchingRoots(_imagePaths(), parents, exePath);
        return TryAdopt(entry.Id, roots, parents, trigger, () => new HostSession(), reported);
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
            if (ProcessRoots.TryFullPath(path, out var full) && string.Equals(full, exePath, StringComparison.OrdinalIgnoreCase))
            {
                matching.Add(pid);
            }
        }

        return ProcessRoots.Topmost(matching, parentOf);
    }

    protected override async Task StartCoreAsync(StartApp command, long received)
    {
        try
        {
            if (!_apps.TryGetValue(command.AppId, out var app))
            {
                FailWith(command, "unknownApp", ErrorCode.AppNotRegistered);
                return;
            }

            // F1: a live process of this app (left by a previous MediaStation instance, or adopted by the probe) is reported, not started a second time.
            if (TryExePath(app, out var exePath) && TryReportExisting(command, reported => TryAdopt(app, exePath, "start", reported)))
            {
                return;
            }

            // The session is registered before the process starts, so a Stop from the gap is not lost (the adoption search above is not covered,
            // as in MoonlightHost); a second start of the same app first closes the previous session instead of orphaning it.
            var session = new HostSession();
            await RegisterForStartAsync(app.Id, session).ConfigureAwait(false);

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

            IHostProcess? started = null;
            try
            {
                started = _startProcess(info);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode is ErrorFileNotFound or ErrorPathNotFound)
            {
                // A missing program is a state of the tile, not a failure of the host: one info entry here, and the one warning comes from the loop (DW-386).
                _log.Info(Src, "nativeStartFailed", new Dictionary<string, object?>
                {
                    ["cmdId"] = command.CmdId,
                    ["appId"] = command.AppId,
                    ["reason"] = "exeNotFound",
                });
                _post(new CommandFailed(command.CmdId, ErrorCode.ClientNotFound));
                return;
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

            // F2: the wait counts from the arrival of the command and ends with one last search of the window.
            var window = FindStartedWindow(app.Id, session, started, received);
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

            ReportStarted(command, session, started, window);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    private void FailWith(StartApp command, string reason, ErrorCode? errorCode = null)
    {
        _log.Warn(Src, "nativeStartFailed", new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
            ["reason"] = reason,
        });
        _post(new CommandFailed(command.CmdId, errorCode ?? (reason is "windowTimeout" or "exitedBeforeWindow" ? ErrorCode.WindowNotFound : ErrorCode.Unexpected)));
    }
}
