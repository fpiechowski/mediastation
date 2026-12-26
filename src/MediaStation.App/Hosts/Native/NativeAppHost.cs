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
/// the entry's <c>exe</c> names (<see cref="NativeExe"/>, also a relative value) with the arguments of the entry that belongs to nobody else
/// (<see cref="NativeAdoption"/>, ticket 2.11) and stays silent without one; <see cref="RenewSession"/> and every <c>SendPage*</c> command stay silent (a native app has no page).
/// The host reports facts and never raises a window itself (AD-14, AD-15): the WindowManager does that after the Orchestrator's command.
/// Work runs on background tasks, so the port methods do not block the Orchestrator loop, and no exception crosses the port (AD-4).
/// The session code (registration, stop, exit watcher, adoption, the wait for the window) is the base <see cref="ProcessAppHost{TSession}"/> shared
/// with <c>MoonlightHost</c> (DW-319, ticket 11.20), so both hosts have the same hardening. <see cref="ProcessExited"/> is sent at most once per
/// started or adopted process (DW-58): a Stop after an exit the watcher already reported logs <c>exitAlreadyReported</c> and sends only
/// <see cref="CommandCompleted"/>. The <c>adopted</c> flag goes to the <c>appWindowAttached</c> log entry and to <see cref="AppWindowAttached.Adopted"/>
/// (a start by this instance is <c>false</c>, a found process <c>true</c>). Each fact of a window says whether the process that owns the window runs as
/// administrator (<see cref="AppWindowAttached.Elevated"/>, AD-26): Home does not work over such a program.
/// <para>
/// A <see cref="StartApp"/> first looks for a live process of the entry by the same rule (F1): the session an earlier probe adopted, or a process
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

    // What the host takes from the registry (AD-25); SetRegistry replaces both values in one reference.
    private sealed record Registry(IReadOnlyDictionary<string, NativeApp> Apps, bool Moonlight);

    private volatile Registry _registry = new(new Dictionary<string, NativeApp>(StringComparer.Ordinal), Moonlight: false);
    private readonly Func<IReadOnlyList<ProcessCommandLine>> _processes;
    private readonly Func<string, IReadOnlyList<string>?> _splitArguments;
    private readonly ForeignProcesses _foreign;
    private readonly Func<global::System.Diagnostics.ProcessStartInfo, IHostProcess?> _startProcess;
    private readonly Func<string, string?> _findExe;
    private readonly Func<int, bool?> _readElevated;

    internal NativeAppHost(
        ILog log,
        Action<IOrchestratorMessage> post,
        IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processParents,
        Func<IReadOnlyList<ProcessCommandLine>> processes,
        Func<global::System.Diagnostics.ProcessStartInfo, IHostProcess?> startProcess,
        Func<int, IHostProcess?> openProcess,
        Func<long, bool> postClose,
        TimeProvider time,
        TimeSpan windowTimeout,
        TimeSpan stoppingTimeout,
        Func<string, IReadOnlyList<string>?> splitArguments,
        ForeignProcesses foreign,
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
            stoppingTimeout,
            new HostEntryNames("nativeProbeFailed", "nativeWatchFailed", "nativeCommandFailed", "nativeAdoptionSearchFailed"))
    {
        ArgumentNullException.ThrowIfNull(processes);
        ArgumentNullException.ThrowIfNull(startProcess);
        ArgumentNullException.ThrowIfNull(splitArguments);
        ArgumentNullException.ThrowIfNull(foreign);
        ArgumentNullException.ThrowIfNull(findExe);
        ArgumentNullException.ThrowIfNull(readElevated);

        _processes = processes;
        _startProcess = startProcess;
        _splitArguments = splitArguments;
        _foreign = foreign;
        _findExe = findExe;
        _readElevated = readElevated;
    }

    public override void SetRegistry(SetAppRegistry command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _registry = new Registry(
            command.Entries.OfType<NativeApp>().ToDictionary(app => app.Id, StringComparer.Ordinal),
            command.Entries.OfType<MoonlightApp>().Any());
    }

    protected override bool? ReadElevated(int pid) => _readElevated(pid);

    /// <summary>A native app's main window has any class.</summary>
    protected override string? WindowClass => null;

    /// <summary>The exit code goes into <see cref="ProcessExited"/>: code 0 after a window is a normal end (AD-31).</summary>
    protected override int? ExitCodeOf(HostSession session, IHostProcess process) => process.ExitCode;

    protected override async Task<IReadOnlyDictionary<string, object?>> StopSessionAsync(HostSession session, StopApp command, Func<TimeSpan> left)
    {
        var outcome = await CloseAndKillAsync(session, left).ConfigureAwait(false);
        return new Dictionary<string, object?> { ["graceful"] = outcome.Graceful };
    }

    protected override void ProbeCore(ProbeExisting command)
    {
        // Own session: the base re-reports its window.
        if (ProbeOwnSession(command))
        {
            return;
        }

        if (!_registry.Apps.TryGetValue(command.AppId, out var entry) || !TryExePath(entry, out var exePath))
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
    /// Adopts the first process that <see cref="NativeAdoption.Roots"/> gives for the entry and that has a window, when the entry has no session yet (two entries with the same file and arguments share one process, AD-10; <see cref="TryAdopt(string, IReadOnlyList{int}, IReadOnlyList{KeyValuePair{int, int}}, string, Func{HostSession}, global::System.Action)"/>);
    /// a root without a window or that cannot be opened is skipped without an entry.
    /// </summary>
    private bool TryAdopt(NativeApp entry, string exePath, string trigger, global::System.Action? reported)
    {
        var parents = _processParents();
        var roots = NativeAdoption.Roots(_processes(), parents, exePath, entry.Args ?? [], _registry.Moonlight, _foreign, _splitArguments);
        return TryAdopt(entry.Id, roots, parents, trigger, () => new HostSession(), reported);
    }

    protected override async Task StartCoreAsync(StartApp command, long received)
    {
        try
        {
            if (!_registry.Apps.TryGetValue(command.AppId, out var app))
            {
                FailWith(command, "unknownApp", ErrorCode.AppNotRegistered);
                return;
            }

            // F1: a live process of this app (left by a previous MediaStation instance, or adopted by the probe) is reported, not started a second time.
            // A process of the same file that is not of this app does not count: the program starts beside it. A single-instance program can then hand
            // over to that process and exit before a window, and the start fails (accepted in ticket 2.11: better than to close a foreign process).
            if (TryExePath(app, out var exePath) && TryReportExisting(command, reported => TryAdopt(app, exePath, "start", reported)))
            {
                return;
            }

            // The session is registered before the process starts, so a Stop from the gap is not lost (the adoption search above is not covered,
            // as in MoonlightHost); a second start of the same app first closes the previous session instead of orphaning it.
            var session = new HostSession();
            await RegisterForStartAsync(app.Id, session, received).ConfigureAwait(false);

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
            // A Stop that came after the window was found takes the session, and the report then posts nothing (DW-320).
            if (window is not null && TryReportStarted(command, session, started, window))
            {
                return;
            }

            // Only our own session is removed (by reference): a newer start may have written the next one already.
            Unregister(app.Id, session);
            var stoppedFromOutside = session.StopRequested;
            var exitedEarly = started.HasExited;
            session.Stopping = true;
            started.KillTree();
            FailWith(command, stoppedFromOutside ? "stoppedDuringStart" : exitedEarly ? "exitedBeforeWindow" : "windowTimeout");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    protected override void FailStoppedStart(StartApp command) => FailWith(command, "stoppedDuringStart");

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
