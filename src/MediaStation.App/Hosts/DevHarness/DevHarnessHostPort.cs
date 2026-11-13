using System;
using System.Collections.Generic;
using System.Diagnostics;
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

namespace MediaStation.App.Hosts.DevHarness;

/// <summary>
/// Host aplikacji <c>moonlight</c> tylko dla dev harnessu (<c>MEDIASTATION_DEV_HARNESS=1</c>, do epic-moonlight-native):
/// uruchamia <c>Moonlight.exe stream</c>, znajduje okno strumienia w drzewie procesów i raportuje <see cref="AppWindowAttached"/>,
/// a przy zamknięciu procesu <see cref="ProcessExited"/>. Aplikacje <c>web</c> mają zawsze BrowserHost (<see cref="HostSelection"/>).
/// Harness sam nie wynosi okna na wierzch (AD-14/15): robi to WindowManager po komendzie Orchestratora. Praca idzie na
/// zadaniach w tle, więc metody portu nie blokują pętli Orchestratora; żaden wyjątek nie przechodzi przez granicę portu (AD-4).
/// <see cref="ProcessExited"/> idzie najwyżej raz na uruchomiony albo adoptowany proces (DW-58, reguła DW-3 z BrowserHosta):
/// Stop po wyjściu zgłoszonym już przez watcher loguje <c>exitAlreadyReported</c> i wysyła tylko <see cref="CommandCompleted"/>.
/// </summary>
internal sealed class DevHarnessHostPort : IAppHostPort
{
    /// <summary>Źródło wpisów logu hosta.</summary>
    public const string Src = "host";

    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan GracefulCloseTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly ILog _log;
    private readonly Action<IOrchestratorMessage> _post;
    private readonly IReadOnlyDictionary<string, MoonlightApp> _apps;
    private readonly IWindowApi _windows;
    private readonly Func<IReadOnlyList<KeyValuePair<int, int>>> _processParents;
    private readonly Func<IReadOnlyList<KeyValuePair<int, string>>> _commandLines;
    private readonly Func<ProcessStartInfo, IBrowserProcess?> _startProcess;
    private readonly Func<int, IBrowserProcess?> _openProcess;
    private readonly Func<string?> _moonlightExe;
    private readonly object _gate = new();
    private readonly Dictionary<string, Session> _sessions = new(StringComparer.Ordinal);

    /// <summary>Aplikacje, których wyjście zgłosił watcher, a które nie dostały jeszcze Stopu ani nowej sesji.</summary>
    private readonly HashSet<string> _exitsReported = new(StringComparer.Ordinal);

    internal DevHarnessHostPort(
        ILog log,
        Action<IOrchestratorMessage> post,
        IReadOnlyDictionary<string, MoonlightApp> apps,
        IWindowApi windows,
        Func<IReadOnlyList<KeyValuePair<int, int>>> processParents,
        Func<IReadOnlyList<KeyValuePair<int, string>>> commandLines,
        Func<ProcessStartInfo, IBrowserProcess?> startProcess,
        Func<int, IBrowserProcess?> openProcess,
        Func<string?> moonlightExe)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(processParents);
        ArgumentNullException.ThrowIfNull(commandLines);
        ArgumentNullException.ThrowIfNull(startProcess);
        ArgumentNullException.ThrowIfNull(openProcess);
        ArgumentNullException.ThrowIfNull(moonlightExe);

        _log = log;
        _post = post;
        _apps = apps;
        _windows = windows;
        _processParents = processParents;
        _commandLines = commandLines;
        _startProcess = startProcess;
        _openProcess = openProcess;
        _moonlightExe = moonlightExe;
    }

    /// <summary>Uruchamia Moonlight i w tle czeka na okno strumienia; wynik wraca jako Event z tym samym <c>cmdId</c>.</summary>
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
    /// Zamyka aplikację (łagodnie, potem drzewo procesów) w tle i potwierdza <see cref="CommandCompleted"/>, a przed nim
    /// <see cref="ProcessExited"/>, jeśli watcher nie zgłosił już tego wyjścia; brak sesji to też sukces (nie ma czego zamykać).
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
    /// Podpina żywe okno strumienia (własna sesja albo proces z linii poleceń, np. po restarcie MediaStation) i raportuje
    /// <see cref="AppWindowAttached"/>; bez takiego okna milczy. Wyszukiwanie jest wolne, więc idzie poza pętlą Orchestratora.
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
            _log.Error(Src, "devHarnessProbeFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
        }
    }

    /// <summary>Bez CDP nie ma sesji do odświeżenia: cisza jest poprawną odpowiedzią.</summary>
    public void Renew(RenewSession command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Harness nie ma transportu do strony, a Orchestrator nie wysyła tej komendy do tego hosta: milczy jak <see cref="Renew"/>.</summary>
    public void SendAction(SendPageAction command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Harness nie ma transportu do strony, a Orchestrator nie wysyła tej komendy do tego hosta: milczy jak <see cref="Renew"/>.</summary>
    public void SendBack(SendPageBack command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Harness nie ma transportu do strony, a Orchestrator nie wysyła tej komendy do tego hosta: milczy jak <see cref="Renew"/>.</summary>
    public void SendPause(SendPagePause command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Harness nie ma transportu do strony: milczy jak <see cref="Renew"/>, a <see cref="StopApp"/> daje termin w Orchestratorze.</summary>
    public void SendPrepareClose(SendPagePrepareClose command)
    {
        ArgumentNullException.ThrowIfNull(command);
    }

    /// <summary>Harness has no transport to a page and the Orchestrator sends this command to <c>web</c> apps only: it stays silent like <see cref="Renew"/>.</summary>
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
                await StopSessionAsync(session).ConfigureAwait(false);
            }

            // DW-58: watcher ustawia flagę i wysyła fakt w jednej sekcji pod `_gate`, a po `Stopping` już milczy. Widziana
            // flaga znaczy więc, że fakt jest w kolejce przed CommandCompleted, a jej brak, że wyślemy go tylko tutaj.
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
                // Własna sesja: albo startuje (Process jeszcze pusty i Start sam zaraportuje okno), albo żyje.
                if (session.Process is { } own && !own.HasExited && FindWindow(own.Id) is { } ownWindow)
                {
                    _post(new AppWindowAttached(command.AppId, ownWindow.Hwnd, own.Id));
                }

                return;
            }

            if (!_apps.TryGetValue(command.AppId, out var entry))
            {
                return;
            }

            foreach (var pid in HarnessMoonlight.MatchingRoots(_commandLines(), entry.Host, entry.App))
            {
                if (FindWindow(pid) is not { } window || _openProcess(pid) is not { } process)
                {
                    continue;
                }

                var adopted = new Session { Process = process };
                lock (_gate)
                {
                    if (_sessions.ContainsKey(command.AppId))
                    {
                        return;
                    }

                    // Nowy proces sesji: stary raport wyjścia nie może uciszyć jego ProcessExited.
                    _exitsReported.Remove(command.AppId);
                    _sessions[command.AppId] = adopted;
                }

                _log.Info(Src, "appWindowAttached", new Dictionary<string, object?>
                {
                    ["appId"] = command.AppId,
                    ["hwnd"] = window.Hwnd,
                    ["rootPid"] = pid,
                });
                _post(new AppWindowAttached(command.AppId, window.Hwnd, pid));
                WatchExit(command.AppId, adopted, process);
                return;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "devHarnessProbeFailed", ex, new Dictionary<string, object?> { ["appId"] = command.AppId });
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

            if (_moonlightExe() is not { } exe)
            {
                FailWith(command, "moonlightNotFound");
                return;
            }

            var envNames = Environment.GetEnvironmentVariables().Keys.Cast<string>().ToList();
            var launch = HarnessMoonlight.BuildLaunch(exe, app.Host, app.App, envNames);

            // Sesja jest zarejestrowana przed startem procesu, więc Stop z luki nie ginie; drugi start tej samej
            // aplikacji najpierw zamyka poprzednią sesję, zamiast ją osierocić.
            var session = new Session();
            Session? previous;
            lock (_gate)
            {
                _sessions.Remove(app.Id, out previous);

                // W tej samej sekcji co zdjęcie: wyjście starego procesu po tym miejscu nie może wysłać ProcessExited
                // w trakcie nowego `Starting`, bo Orchestrator przeszedłby w `Failed`.
                if (previous is not null)
                {
                    previous.Stopping = true;
                    previous.StopRequested = true;
                }

                // Nowy proces sesji: stary raport wyjścia nie może uciszyć jego ProcessExited.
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

            HarnessMoonlight.Apply(info, launch);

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
                ["commandLine"] = $"\"{exe}\" {string.Join(' ', launch.Args)}",
                ["args"] = launch.Args,
                ["workingDirectory"] = info.WorkingDirectory,
                ["removedEnvironment"] = launch.EnvironmentToRemove,
                ["environment"] = HarnessMoonlight.DescribeEnvironment(
                    info.Environment.Select(kv => new KeyValuePair<string, string?>(kv.Key, kv.Value))),
                ["pid"] = started.Id,
            });
            LogStage(app.Id, "started", started);

            var window = session.Stopping ? null : WaitForWindow(session, started);
            if (window is null || session.Stopping)
            {
                // Sesję zdejmujemy tylko własną (reference): nowszy start mógł już wpisać następną.
                Unregister(app.Id, session);
                var stoppedFromOutside = session.StopRequested;
                if (!stoppedFromOutside)
                {
                    LogStage(app.Id, "windowTimeout", started);
                }

                session.Stopping = true;
                started.KillTree();
                FailWith(command, stoppedFromOutside ? "stoppedDuringStart" : "windowTimeout");
                return;
            }

            _log.Info(Src, "appWindowAttached", new Dictionary<string, object?>
            {
                ["appId"] = app.Id,
                ["hwnd"] = window.Hwnd,
                ["class"] = window.ClassName,
                ["rootPid"] = started.Id,
            });
            _post(new AppWindowAttached(app.Id, window.Hwnd, started.Id));
            _post(new CommandCompleted(command.CmdId));

            WatchExit(app.Id, session, started);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Fail(command, ex);
        }
    }

    private void WatchExit(string appId, Session session, IBrowserProcess process)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);

                // DW-58: decyzja, flaga, wyrejestrowanie i ProcessExited w jednej sekcji pod `_gate` (reguła DW-3 z
                // BrowserHosta). `_post` tylko wkłada do kolejki pętli, więc nie blokuje pod zamkiem.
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

                    _log.Info(Src, "processExited", new Dictionary<string, object?> { ["appId"] = appId });
                    _post(new ProcessExited(appId));
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _log.Error(Src, "devHarnessWatchFailed", ex, new Dictionary<string, object?> { ["appId"] = appId });
            }
        });
    }

    /// <summary>Czeka na okno strumienia w drzewie procesu; wyjście procesu albo zatrzymanie sesji przerywa czekanie od razu.</summary>
    private WindowInfo? WaitForWindow(Session session, IBrowserProcess process)
    {
        var clock = Stopwatch.StartNew();
        return HarnessWait.FindWindow(
            () => FindWindow(process.Id),
            () => process.HasExited,
            () => session.Stopping,
            () => Thread.Sleep(PollInterval),
            () => clock.Elapsed,
            WindowTimeout);
    }

    private static IReadOnlyList<string> ReadMoonlightLogLines()
    {
        try
        {
            var files = new DirectoryInfo(Path.GetTempPath()).GetFiles("Moonlight-*.log")
                .Select(f => new KeyValuePair<string, DateTime>(f.FullName, f.LastWriteTimeUtc));
            if (HarnessMoonlight.LatestLogFile(files) is not { } latest)
            {
                return [];
            }

            using var stream = new FileStream(latest, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var lines = new List<string>();
            while (reader.ReadLine() is { } line)
            {
                lines.Add(line);
            }

            return lines;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern int GetWindowTextW(IntPtr hWnd, System.Text.StringBuilder text, int maxCount);

    private static string TitleOf(long hwnd)
    {
        try
        {
            var text = new System.Text.StringBuilder(256);
            return GetWindowTextW((IntPtr)hwnd, text, text.Capacity) > 0 ? text.ToString() : string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private void LogStage(string appId, string stage, IBrowserProcess process)
    {
        try
        {
            var data = new Dictionary<string, object?>
            {
                ["appId"] = appId,
                ["stage"] = stage,
                ["pid"] = process.Id,
                ["exited"] = process.HasExited,
                ["expectedWindowClass"] = HarnessMoonlight.StreamWindowClass,
            };

            if (stage == "windowTimeout")
            {
                var tree = WindowTreePicker.Descendants(process.Id, _processParents());
                var snapshot = _windows.EnumerateTopLevel().ToList();
                data["windows"] = snapshot
                    .Where(w => tree.Contains(w.Pid))
                    .Select(w => $"hwnd={w.Hwnd} pid={w.Pid} class={w.ClassName} title=\"{TitleOf(w.Hwnd)}\" visible={w.Visible} owner={w.HasOwner}")
                    .ToList();
                foreach (var (key, value) in HarnessMoonlight.TimeoutDiagnostics(snapshot, tree, HarnessMoonlight.StreamWindowClass, ReadMoonlightLogLines()))
                {
                    data[key] = value;
                }

                _log.Warn(Src, "appLaunchStage", data);
            }
            else
            {
                _log.Info(Src, "appLaunchStage", data);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _log.Error(Src, "devHarnessStageLogFailed", ex, new Dictionary<string, object?> { ["appId"] = appId });
        }
    }

    private WindowInfo? FindWindow(int rootPid)
    {
        var tree = WindowTreePicker.Descendants(rootPid, _processParents());
        return WindowTreePicker.Pick(_windows.EnumerateTopLevel(), tree, HarnessMoonlight.StreamWindowClass);
    }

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

    /// <summary>Łagodne zamknięcie okna głównego (do 3 s), potem zabicie całego drzewa procesów.</summary>
    private async Task StopSessionAsync(Session session)
    {
        // Pod `_gate`, bo watcher decyduje o raporcie w sekcji pod tym samym zamkiem: po tym miejscu już milczy.
        lock (_gate)
        {
            session.Stopping = true;
            session.StopRequested = true;
        }

        if (session.Process is not { } process)
        {
            return;
        }

        process.CloseMainWindow();
        using (var grace = new CancellationTokenSource(GracefulCloseTimeout))
        {
            try
            {
                await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Okno nie zamknęło się w 3 s albo procesu nie da się obserwować: zostaje zabicie drzewa, bo sesja jest
                // już zdjęta, a watcher wyciszony.
            }
        }

        process.KillTree();
    }

    private void FailWith(StartApp command, string reason)
    {
        _log.Warn(Src, "devHarnessStartFailed", new Dictionary<string, object?>
        {
            ["cmdId"] = command.CmdId,
            ["appId"] = command.AppId,
            ["reason"] = reason,
        });
        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    private void Fail(Command command, Exception ex)
    {
        _log.Error(Src, "devHarnessCommandFailed", ex, new Dictionary<string, object?> { ["cmdId"] = command.CmdId });
        _post(new CommandFailed(command.CmdId, ErrorCode.Unexpected));
    }

    private sealed class Session
    {
        public volatile IBrowserProcess? Process;

        /// <summary>Sesja jest zamykana (Stop, ponowny start albo timeout): watcher nie raportuje <see cref="ProcessExited"/>.</summary>
        public volatile bool Stopping;

        /// <summary>Zamknięcie zażądane z zewnątrz (Stop albo ponowny start), a nie z timeoutu okna.</summary>
        public volatile bool StopRequested;

        /// <summary>Watcher zgłosił wyjście tego procesu; czytane i ustawiane pod <c>_gate</c>.</summary>
        public bool ExitReported;
    }
}
