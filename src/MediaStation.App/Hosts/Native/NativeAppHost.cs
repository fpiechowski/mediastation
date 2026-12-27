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
/// A <see cref="StoreApp"/> (AD-31, ticket 2.7) starts by its AUMID through <c>ActivateApplication</c>. Its window is usually a frame of
/// <c>ApplicationFrameHost</c>, so the host takes the window with the AUMID of the program, then a window of the tree of the activated process; that
/// process is the <c>rootPid</c>, gives <c>elevated</c> and is the only tree a stop may kill. The host never ends <c>ApplicationFrameHost</c>, the Windows
/// desktop or MediaStation, and a failed start ends the program only when this start ran it. A probe does not adopt a program of the Store.
/// </para>
/// <para>
/// A program that survives a stop (a program with higher rights, a kill that Windows refuses) is kept: the stop fails, <see cref="ProcessExited"/> waits for
/// the real end, and a start that cannot close it fails with the reason <c>previousStillRuns</c> and runs no second copy (ticket 2.12).
/// </para>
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

    private const string FrameHostExe = "ApplicationFrameHost.exe";
    private const string DesktopExe = "explorer.exe";

    // The window of an app of the Store inside its frame; on top level it is not yet, or no more, on the screen.
    private const string CoreWindowClass = "Windows.UI.Core.CoreWindow";

    // What the host takes from the registry (AD-25); SetRegistry replaces both values in one reference.
    private sealed record Registry(IReadOnlyDictionary<string, NativeApp> Apps, bool Moonlight);

    private volatile Registry _registry = new(new Dictionary<string, NativeApp>(StringComparer.Ordinal), Moonlight: false);
    private readonly Func<IReadOnlyList<ProcessCommandLine>> _processes;
    private readonly Func<string, IReadOnlyList<string>?> _splitArguments;
    private readonly ForeignProcesses _foreign;
    private readonly Func<global::System.Diagnostics.ProcessStartInfo, IHostProcess?> _startProcess;
    private readonly Func<string, string?> _findExe;
    private readonly Func<int, bool?> _readElevated;
    private readonly Func<string, StoreActivation> _activate;
    private readonly Func<string, bool> _isStoreAppMissing;
    private readonly Func<int, string?> _imagePath;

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
        Func<int, bool?> readElevated,
        Func<string, StoreActivation> activate,
        Func<string, bool> isStoreAppMissing,
        Func<int, string?> imagePath)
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
        ArgumentNullException.ThrowIfNull(activate);
        ArgumentNullException.ThrowIfNull(isStoreAppMissing);
        ArgumentNullException.ThrowIfNull(imagePath);

        _processes = processes;
        _startProcess = startProcess;
        _splitArguments = splitArguments;
        _foreign = foreign;
        _findExe = findExe;
        _readElevated = readElevated;
        _activate = activate;
        _isStoreAppMissing = isStoreAppMissing;
        _imagePath = imagePath;
    }

    public override void SetRegistry(SetAppRegistry command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _registry = new Registry(
            command.Entries.OfType<NativeApp>().ToDictionary(app => app.Id, StringComparer.Ordinal),
            command.Entries.OfType<MoonlightApp>().Any());
    }

    protected override bool? ReadElevated(int pid) => _readElevated(pid);

    /// <summary>The frame of a program of the Store belongs to <c>ApplicationFrameHost</c>, so its activated process says whether it is administrator.</summary>
    protected override int ElevationPid(HostSession session, WindowInfo window) =>
        session is { Aumid: not null, Process: { } process } ? process.Id : window.Pid;

    /// <summary>
    /// For a session of a program of the Store: the shown window with the AUMID of the program, else a shown window of the activated process tree (an app
    /// without a frame). A <c>CoreWindow</c> is never the window: it moves into its frame, and then it is no top-level window. A cloaked window that is not
    /// minimized is not on the screen: a suspended app keeps one. The AUMID comes from the session, not from the registry, because after
    /// <c>setProgram</c> the old program still runs. Any other session: the rule of the base.
    /// </summary>
    protected override WindowInfo? PickWindow(string appId, IEnumerable<WindowInfo> windows, ISet<int> tree)
    {
        if (CurrentSession(appId)?.Aumid is not { } aumid)
        {
            return base.PickWindow(appId, windows, tree);
        }

        var shown = windows
            .Where(window => window is { Visible: true, HasOwner: false } && window.ClassName != CoreWindowClass && (!_windows.IsCloaked(window.Hwnd) || _windows.IsIconic(window.Hwnd)))
            .ToList();
        return shown.FirstOrDefault(window => string.Equals(_windows.AppUserModelId(window.Hwnd), aumid, StringComparison.OrdinalIgnoreCase))
            ?? shown.FirstOrDefault(window => tree.Contains(window.Pid));
    }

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

        // A program of the Store is not adopted: nothing says which process of it is this tile's.
        if (!_registry.Apps.TryGetValue(command.AppId, out var entry) || entry is StoreApp || !TryExePath(entry, out var exePath))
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

            if (app is StoreApp store)
            {
                await StartStoreAppAsync(command, store, received).ConfigureAwait(false);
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
            if (!await RegisterForStartAsync(app.Id, session, received).ConfigureAwait(false))
            {
                FailWith(command, "previousStillRuns");
                return;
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

            IHostProcess? started = null;
            try
            {
                started = _startProcess(info);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode is ErrorFileNotFound or ErrorPathNotFound)
            {
                FailMissing(command);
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

    // The start of a program of the Store (AD-31, E02-REQ-17): a live adopted session is reported; else the activation, then the wait for the window as for
    // an exe. The process list from before the activation says whether this start ran the program, so a failed start ends only a program that it ran.
    private async Task StartStoreAppAsync(StartApp command, StoreApp app, long received)
    {
        if (TryReportExisting(command, static _ => false))
        {
            return;
        }

        var session = new HostSession { Aumid = app.Aumid };
        if (!await RegisterForStartAsync(app.Id, session, received).ConfigureAwait(false))
        {
            FailWith(command, "previousStillRuns");
            return;
        }

        try
        {
            var before = _processParents().Select(pair => pair.Key).ToHashSet();
            var activation = _activate(app.Aumid);
            if (activation.HResult < 0)
            {
                Unregister(app.Id, session);
                if (_isStoreAppMissing(app.Aumid))
                {
                    FailMissing(command);
                }
                else
                {
                    FailWith(command, "activationFailed", hresult: activation.HResult);
                }

                return;
            }

            var pid = activation.ProcessId;
            _log.Info(Src, "appLaunch", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["aumid"] = app.Aumid,
                ["pid"] = pid,
            });

            if (IsForeignProcess(pid))
            {
                Unregister(app.Id, session);
                FailWith(command, "foreignProcess");
                return;
            }

            // An empty list is a failed read: then nothing says that this start ran the program, so it never ends it.
            session.Adopted = before.Count == 0 || before.Contains(pid);
            if (OpenCandidate(pid) is not { } process)
            {
                Unregister(app.Id, session);
                FailWith(command, "exitedBeforeWindow");
                return;
            }

            session.Process = process;
            var window = FindStartedWindow(app.Id, session, process, received);
            if (window is not null && TryReportStarted(command, session, process, window))
            {
                return;
            }

            var exitedEarly = process.HasExited;
            var stoppedFromOutside = EndFailedStart(app.Id, session);
            FailWith(command, stoppedFromOutside ? "stoppedDuringStart" : exitedEarly ? "exitedBeforeWindow" : "windowTimeout");
        }
        catch
        {
            EndFailedStart(app.Id, session);
            throw;
        }
    }

    // Ends the session of a failed start: the program only when this start ran it, else only the process object. A Stop that took the session closes the
    // process itself and still uses the object. Returns whether a Stop took it.
    private bool EndFailedStart(string appId, HostSession session)
    {
        // After this no Stop takes the session, so StopRequested says whether one took it before.
        Unregister(appId, session);
        var stoppedFromOutside = session.StopRequested;
        session.Stopping = true;
        if (!session.Adopted)
        {
            session.Process?.KillTree();
        }
        else if (!stoppedFromOutside)
        {
            session.Process?.Dispose();
        }

        return stoppedFromOutside;
    }

    // The activation gives the process of the program. ApplicationFrameHost, the Windows desktop and MediaStation are none, and a stop would end them.
    private bool IsForeignProcess(int pid)
    {
        if (pid <= 0)
        {
            return true;
        }

        var file = Path.GetFileName(_imagePath(pid));
        if (string.Equals(file, FrameHostExe, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // When Windows names no desktop, no explorer.exe is safe (as for the adoption, AD-10).
        var desktop = _foreign.DesktopShellPid();
        if (desktop is null && string.Equals(file, DesktopExe, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // An empty list is a failed read: nothing says then that MediaStation and the desktop are not below the process, so a stop could end them.
        var parents = _processParents();
        if (parents.Count == 0)
        {
            return true;
        }

        var tree = WindowTreePicker.Descendants(pid, parents);
        return tree.Contains(_foreign.OwnPid) || (desktop is { } shell && tree.Contains(shell));
    }

    protected override void FailStoppedStart(StartApp command) => FailWith(command, "stoppedDuringStart");

    // A missing program is a state of the tile, not a failure of the host: one info entry here, and the one warning comes from the loop (DW-386).
    private void FailMissing(StartApp command)
    {
        _log.Info(Src, "nativeStartFailed", new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
            ["reason"] = "exeNotFound",
        });
        _post(new CommandFailed(command.CmdId, ErrorCode.ClientNotFound));
    }

    private void FailWith(StartApp command, string reason, ErrorCode? errorCode = null, int? hresult = null)
    {
        var entry = new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
            ["reason"] = reason,
        };
        if (hresult is { } result)
        {
            entry["hresult"] = $"0x{result:X8}";
        }

        _log.Warn(Src, "nativeStartFailed", entry);
        _post(new CommandFailed(command.CmdId, errorCode ?? (reason is "windowTimeout" or "exitedBeforeWindow" ? ErrorCode.WindowNotFound : ErrorCode.Unexpected)));
    }
}
