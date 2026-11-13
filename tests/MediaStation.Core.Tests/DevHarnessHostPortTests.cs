using System.Diagnostics;
using MediaStation.App.Hosts.Browser;
using MediaStation.App.Hosts.DevHarness;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// Reguła jednego wyjścia dev harnessu (DW-58) przez <see cref="IAppHostPort"/>: fałszywy proces, okno i log, bez procesów
/// systemu. Liczba i kolejność faktów są sprawdzane dopiero po ustaniu pracy w tle (<see cref="Harness.Settled"/>).
/// </summary>
public class DevHarnessHostPortTests
{
    private const string AppId = "stream";
    private const int FirstPid = 500;
    private const string Exe = @"C:\M\Moonlight.exe";

    private static readonly MoonlightApp Moon = new(AppId, AppCategory.Game, "S", "s.png", "desktop", "Desktop");

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Send_back_publishes_nothing_and_logs_nothing()
    {
        var h = new Harness();

        var exception = Record.Exception(() => h.Port.SendBack(new SendPageBack(5, AppId, AdoptionPending: false)));

        Assert.Null(exception);
        Assert.Empty(h.Posted);
        Assert.Empty(h.Log.Entries);
    }

    [Fact]
    public void Send_pause_publishes_nothing_and_logs_nothing()
    {
        var h = new Harness();

        var exception = Record.Exception(() => h.Port.SendPause(new SendPagePause(5, AppId, AdoptionPending: false)));

        Assert.Null(exception);
        Assert.Empty(h.Posted);
        Assert.Empty(h.Log.Entries);
    }

    [Fact]
    public void Send_prepare_close_publishes_nothing_and_logs_nothing()
    {
        var h = new Harness();

        var exception = Record.Exception(() => h.Port.SendPrepareClose(new SendPagePrepareClose(5, AppId, AppFailed: false, AdoptionPending: false)));

        Assert.Null(exception);
        Assert.Empty(h.Posted);
        Assert.Empty(h.Log.Entries);
    }

    [Fact]
    public async Task Stop_after_a_reported_exit_sends_only_command_completed()
    {
        var h = new Harness();
        var process = await h.StartAttached(1);

        process.Exit();
        await h.WaitPosted(3);
        Assert.Equal(new ProcessExited(AppId), h.Posted[2]);

        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(4);

        Assert.Equal(new CommandCompleted(2), h.Posted[3]);
        var already = Assert.Single(h.Log.Entries, e => e.Msg == "exitAlreadyReported");
        Assert.Equal(AppId, already.Data!["appId"]);
        Assert.Equal(2L, already.Data!["cmdId"]);
    }

    [Fact]
    public async Task Stop_of_a_live_session_reports_the_exit_once_and_the_watcher_stays_silent()
    {
        var h = new Harness();
        var process = await h.StartAttached(1);

        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], h.Posted.Skip(2));
        Assert.True(process.HasExited);
        Assert.Equal(1, process.CloseCalls);
        Assert.Equal(1, process.KillCalls);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    [Fact]
    public async Task Stop_kills_the_tree_when_the_window_ignores_the_graceful_close()
    {
        var h = new Harness();
        var process = await h.StartAttached(1);
        process.IgnoreClose = true;

        h.Port.Stop(new StopApp(2, AppId));
        await h.WaitPosted(4, TimeSpan.FromSeconds(15));
        await h.Settled(4);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], h.Posted.Skip(2));
        Assert.Equal(1, process.KillCalls);
    }

    [Fact]
    public async Task Stop_without_a_session_or_a_report_sends_both_facts()
    {
        var h = new Harness();

        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(2);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], h.Posted);
    }

    [Fact]
    public async Task A_second_stop_after_a_report_has_no_report_left_to_consume()
    {
        var h = new Harness();
        var process = await h.StartAttached(1);
        process.Exit();
        await h.WaitPosted(3);
        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(4);

        h.Port.Stop(new StopApp(3, AppId));
        await h.Settled(6);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(3)], h.Posted.Skip(4));
    }

    [Fact]
    public async Task A_new_start_clears_the_old_report_so_stop_reports_the_new_process()
    {
        var h = new Harness();
        var first = await h.StartAttached(1);
        first.Exit();
        await h.WaitPosted(3);

        var second = await h.StartAttached(2);
        h.Port.Stop(new StopApp(3, AppId));
        await h.Settled(7);

        Assert.Equal(new AppWindowAttached(AppId, second.Id, second.Id), h.Posted[3]);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(3)], h.Posted.Skip(5));
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    [Fact]
    public async Task An_adopted_session_follows_the_same_rule()
    {
        var h = new Harness();
        var process = h.Adoptable(FirstPid);

        h.Port.Probe(new ProbeExisting(1, AppId));
        await h.WaitPosted(1);
        Assert.Equal(new AppWindowAttached(AppId, FirstPid, FirstPid), h.Posted[0]);

        process.Exit();
        await h.WaitPosted(2);
        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(3);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], h.Posted.Skip(1));
        Assert.Single(h.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    [Fact]
    public async Task Adoption_clears_the_old_report_so_stop_reports_the_adopted_process()
    {
        var h = new Harness();
        var first = await h.StartAttached(1);
        first.Exit();
        await h.WaitPosted(3);
        var adopted = h.Adoptable(900);

        h.Port.Probe(new ProbeExisting(2, AppId));
        await h.WaitPosted(4);
        h.Port.Stop(new StopApp(3, AppId));
        await h.Settled(6);

        Assert.Equal(new AppWindowAttached(AppId, adopted.Id, adopted.Id), h.Posted[3]);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(3)], h.Posted.Skip(4));
    }

    [Fact]
    public async Task Probe_skips_a_candidate_that_cannot_be_opened()
    {
        var h = new Harness();
        h.AddWindow(FirstPid);
        h.AddCommandLine(FirstPid);
        var open = h.Adoptable(900);

        h.Port.Probe(new ProbeExisting(1, AppId));
        await h.Settled(1);

        Assert.Equal([new AppWindowAttached(AppId, open.Id, open.Id)], h.Posted);
    }

    [Fact]
    public async Task Probe_is_silent_without_a_candidate()
    {
        var h = new Harness();

        h.Port.Probe(new ProbeExisting(1, AppId));
        await h.Settled(0);

        Assert.Empty(h.Posted);
    }

    /// <summary>Proces kończy się równolegle ze Stopem: niezależnie od przeplotu jeden fakt, zawsze przed wynikiem komendy.</summary>
    [Fact]
    public async Task A_process_exiting_during_stop_gives_exactly_one_exit_before_command_completed()
    {
        for (var round = 0; round < 100; round++)
        {
            var h = new Harness();
            var process = await h.StartAttached(1);
            process.IgnoreClose = round % 2 == 0;

            var stop = Task.Run(() => h.Port.Stop(new StopApp(2, AppId)), Ct);
            var exit = Task.Run(process.Exit, Ct);
            await Task.WhenAll(stop, exit);
            await h.WaitPosted(4);
            await Task.Delay(20, Ct);

            Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], h.Posted.Skip(2));
        }
    }

    [Fact]
    public async Task Start_without_moonlight_exe_fails_the_command_with_a_log_entry()
    {
        var h = new Harness(moonlightExe: null);

        h.Port.Start(new StartApp(1, AppId));
        await h.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), h.Posted[0]);
        Assert.Equal("moonlightNotFound", Assert.Single(h.Log.Entries, e => e.Msg == "devHarnessStartFailed").Data!["reason"]);
    }

    [Fact]
    public async Task Start_of_an_unknown_app_fails_the_command()
    {
        var h = new Harness();

        h.Port.Start(new StartApp(1, "other"));
        await h.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), h.Posted[0]);
    }

    [Fact]
    public async Task A_throwing_process_start_fails_the_command_and_nothing_crosses_the_port()
    {
        var h = new Harness { StartThrows = true };

        h.Port.Start(new StartApp(1, AppId));
        await h.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), h.Posted[0]);
        Assert.Single(h.Log.Entries, e => e.Msg == "devHarnessCommandFailed");
    }

    [Fact]
    public async Task Start_returning_no_process_fails_the_command()
    {
        var h = new Harness();

        h.Port.Start(new StartApp(1, AppId));
        await h.Settled(1);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), h.Posted[0]);
        Assert.Equal("processStartFailed", Assert.Single(h.Log.Entries, e => e.Msg == "devHarnessStartFailed").Data!["reason"]);
    }

    [Fact]
    public async Task A_second_start_closes_the_live_session_without_an_exit_fact()
    {
        var h = new Harness();
        var first = await h.StartAttached(1);

        var second = await h.StartAttached(2);

        Assert.Equal(1, first.CloseCalls);
        Assert.Equal(1, first.KillCalls);
        Assert.Equal(new AppWindowAttached(AppId, second.Id, second.Id), h.Posted[2]);
        await h.Settled(4);
        Assert.DoesNotContain(h.Posted, m => m is ProcessExited);

        h.Port.Stop(new StopApp(3, AppId));
        await h.Settled(6);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(3)], h.Posted.Skip(4));
    }

    [Fact]
    public async Task Stop_during_the_window_wait_fails_the_start_and_reports_one_exit()
    {
        var h = new Harness();
        var process = h.StartWithoutWindow(1);
        await h.WaitLog("appLaunch");

        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(3);

        var exit = h.Posted.ToList().FindIndex(m => m is ProcessExited);
        Assert.True(exit >= 0, "Brak ProcessExited.");
        Assert.True(exit < h.Posted.ToList().IndexOf(new CommandCompleted(2)), "CommandCompleted przed ProcessExited.");
        Assert.Contains(new CommandFailed(1, ErrorCode.Unexpected), h.Posted);
        Assert.Contains(new CommandCompleted(2), h.Posted);
        Assert.DoesNotContain(h.Posted, m => m is AppWindowAttached);
        Assert.Equal("stoppedDuringStart", Assert.Single(h.Log.Entries, e => e.Msg == "devHarnessStartFailed").Data!["reason"]);
        Assert.True(process.KillCalls >= 1);
        Assert.True(process.HasExited);
    }

    [Fact]
    public async Task A_process_exiting_before_its_window_fails_the_start_early_without_an_exit_fact()
    {
        var h = new Harness();
        var clock = Stopwatch.StartNew();
        var process = h.StartWithoutWindow(1);
        await h.WaitLog("appLaunch");

        process.Exit();
        await h.Settled(1);
        clock.Stop();

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), h.Posted[0]);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Start padł dopiero po {clock.Elapsed}.");
        Assert.Equal("windowTimeout", Assert.Single(h.Log.Entries, e => e.Msg == "devHarnessStartFailed").Data!["reason"]);
        var stage = Assert.Single(h.Log.Entries, e => e.Msg == "appLaunchStage" && Equals(e.Data!["stage"], "windowTimeout"));
        Assert.Equal(true, stage.Data!["exited"]);

        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(3);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], h.Posted.Skip(1));
    }

    [Fact]
    public async Task A_timed_wait_that_throws_during_stop_still_kills_the_tree()
    {
        var h = new Harness();
        var process = await h.StartAttached(1);
        process.IgnoreClose = true;
        process.ThrowOnTimedWait = true;

        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(4);

        Assert.Equal(1, process.KillCalls);
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(2)], h.Posted.Skip(2));
    }

    [Fact]
    public async Task Start_runs_the_stream_arguments_and_logs_the_launch_for_this_host()
    {
        const string Variable = "MEDIASTATION_DEVHARNESSPORT_TEST";
        Environment.SetEnvironmentVariable(Variable, "1");
        try
        {
            var h = new Harness();

            await h.StartAttached(1);

            var info = Assert.Single(h.Starts);
            Assert.Equal(Exe, info.FileName);
            Assert.Equal(["stream", "desktop", "Desktop", "--display-mode", "borderless", "--mute-on-focus-loss"], info.ArgumentList);
            Assert.Equal(@"C:\M", info.WorkingDirectory);
            Assert.False(info.Environment.ContainsKey(Variable));
            var launch = Assert.Single(h.Log.Entries, e => e.Msg == "appLaunch");
            Assert.Equal(DevHarnessHostPort.Src, launch.Src);
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, null);
        }
    }

    [Fact]
    public async Task The_harness_never_raises_a_window_by_itself()
    {
        var h = new Harness();
        var process = await h.StartAttached(1);
        process.Exit();
        await h.WaitPosted(3);
        h.Port.Stop(new StopApp(2, AppId));
        await h.Settled(4);

        Assert.Equal(0, h.Windows.RaiseCalls);
    }

    /// <summary>Port z fałszywym światem: każdy start daje nowy proces z własnym oknem klasy strumienia.</summary>
    private sealed class Harness
    {
        private readonly object _gate = new();
        private readonly List<IOrchestratorMessage> _posted = [];
        private readonly List<ProcessStartInfo> _starts = [];
        private readonly Dictionary<int, FakeProcess> _openable = [];
        private readonly List<KeyValuePair<int, string>> _commandLines = [];
        private int _nextPid = FirstPid;
        private FakeProcess? _pendingStart;

        public Harness(string? moonlightExe = Exe)
        {
            Port = new DevHarnessHostPort(
                Log,
                Post,
                new Dictionary<string, MoonlightApp>(StringComparer.Ordinal) { [AppId] = Moon },
                Windows,
                () => [],
                CommandLines,
                StartProcess,
                OpenProcess,
                () => moonlightExe);
        }

        public RecordingLog Log { get; } = new();

        public FakeWindows Windows { get; } = new();

        public IAppHostPort Port { get; }

        public volatile bool StartThrows;

        public IReadOnlyList<IOrchestratorMessage> Posted
        {
            get
            {
                lock (_gate)
                {
                    return _posted.ToArray();
                }
            }
        }

        public IReadOnlyList<ProcessStartInfo> Starts
        {
            get
            {
                lock (_gate)
                {
                    return _starts.ToArray();
                }
            }
        }

        public async Task<FakeProcess> StartAttached(long cmdId)
        {
            var before = Posted.Count;
            FakeProcess started;
            lock (_gate)
            {
                started = new FakeProcess(_nextPid);
                _pendingStart = started;
                _nextPid += 100;
            }

            AddWindow(started.Id);
            Port.Start(new StartApp(cmdId, AppId));
            await WaitPosted(before + 2);
            Assert.Equal(new CommandCompleted(cmdId), Posted[before + 1]);
            return started;
        }

        /// <summary>Start procesu, który nie dostaje okna: port zostaje w czekaniu, dopóki test czegoś nie zrobi.</summary>
        public FakeProcess StartWithoutWindow(long cmdId)
        {
            var started = new FakeProcess(_nextPid);
            lock (_gate)
            {
                _pendingStart = started;
                _nextPid += 100;
            }

            Port.Start(new StartApp(cmdId, AppId));
            return started;
        }

        public async Task WaitLog(string msg)
        {
            var deadline = DateTime.UtcNow + Wait;
            while (!Log.Entries.Any(e => e.Msg == msg))
            {
                if (DateTime.UtcNow > deadline)
                {
                    Assert.Fail($"Brak wpisu logu {msg}.");
                }

                await Task.Delay(5, Ct);
            }
        }

        /// <summary>Żywy proces do adopcji: pasująca linia poleceń, okno strumienia i uchwyt z <c>openProcess</c>.</summary>
        public FakeProcess Adoptable(int pid)
        {
            var process = new FakeProcess(pid);
            lock (_gate)
            {
                _openable[pid] = process;
            }

            AddCommandLine(pid);
            AddWindow(pid);
            return process;
        }

        public void AddCommandLine(int pid)
        {
            lock (_gate)
            {
                _commandLines.Add(new(pid, $@"{Exe} stream desktop Desktop"));
            }
        }

        public void AddWindow(int pid) =>
            Windows.Add(new WindowInfo(pid, pid, HarnessMoonlight.StreamWindowClass, Visible: true, HasOwner: false));

        public Task WaitPosted(int count) => WaitPosted(count, Wait);

        public async Task WaitPosted(int count, TimeSpan wait)
        {
            var deadline = DateTime.UtcNow + wait;
            while (Posted.Count < count)
            {
                if (DateTime.UtcNow > deadline)
                {
                    Assert.Fail($"Oczekiwano {count} faktów, są: {string.Join(", ", Posted)}.");
                }

                await Task.Delay(5, Ct);
            }
        }

        /// <summary>Czeka na <paramref name="count"/> faktów i daje pracy w tle czas na ewentualny fakt nadmiarowy.</summary>
        public async Task Settled(int count)
        {
            await WaitPosted(count);
            await Task.Delay(150, Ct);
            Assert.Equal(count, Posted.Count);
        }

        private void Post(IOrchestratorMessage message)
        {
            lock (_gate)
            {
                _posted.Add(message);
            }
        }

        private IReadOnlyList<KeyValuePair<int, string>> CommandLines()
        {
            lock (_gate)
            {
                return _commandLines.ToArray();
            }
        }

        private IBrowserProcess? StartProcess(ProcessStartInfo info)
        {
            if (StartThrows)
            {
                throw new InvalidOperationException("start failed");
            }

            lock (_gate)
            {
                _starts.Add(info);
                return _pendingStart;
            }
        }

        private IBrowserProcess? OpenProcess(int pid)
        {
            lock (_gate)
            {
                return _openable.GetValueOrDefault(pid);
            }
        }
    }

    private sealed class FakeProcess(int id) : IBrowserProcess
    {
        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _closeCalls;
        private int _killCalls;

        public volatile bool IgnoreClose;

        /// <summary>Oczekiwanie z tokenem, który da się anulować (okno łaski Stopu, nie watcher), rzuca jak martwy uchwyt procesu.</summary>
        public volatile bool ThrowOnTimedWait;

        public int Id => id;

        public bool HasExited => _exited.Task.IsCompleted;

        public int? ExitCode => HasExited ? 0 : null;

        public int CloseCalls => Volatile.Read(ref _closeCalls);

        public int KillCalls => Volatile.Read(ref _killCalls);

        public Task WaitForExitAsync(CancellationToken cancellationToken) =>
            ThrowOnTimedWait && cancellationToken.CanBeCanceled
                ? throw new InvalidOperationException("no process handle")
                : _exited.Task.WaitAsync(cancellationToken);

        public void CloseMainWindow()
        {
            Interlocked.Increment(ref _closeCalls);
            if (!IgnoreClose)
            {
                Exit();
            }
        }

        public void KillTree()
        {
            Interlocked.Increment(ref _killCalls);
            Exit();
        }

        public void Exit() => _exited.TrySetResult();
    }

    /// <summary>Lista okien i licznik operacji, które wynosiłyby okno (harness nie ma prawa ich użyć, AD-14/15).</summary>
    private sealed class FakeWindows : IWindowApi
    {
        private readonly object _gate = new();
        private readonly List<WindowInfo> _windows = [];
        private int _raiseCalls;

        public int RaiseCalls => Volatile.Read(ref _raiseCalls);

        public void Add(WindowInfo window)
        {
            lock (_gate)
            {
                _windows.Add(window);
            }
        }

        public IReadOnlyList<WindowInfo> EnumerateTopLevel()
        {
            lock (_gate)
            {
                return _windows.ToArray();
            }
        }

        public bool IsWindow(long hwnd) => true;

        public bool IsIconic(long hwnd) => false;

        public bool IsVisible(long hwnd) => true;

        public bool IsChromiumKiosk(long hwnd) => false;

        public bool ShowAsync(long hwnd, WindowShow show) => Raised();

        public bool RaiseAsync(long hwnd) => Raised();

        public bool ShowOskWindow(long hwnd) => Raised();

        public bool SetForeground(long hwnd) => Raised();

        public bool SimulateAlt() => Raised();

        public bool SetForegroundAttached(long hwnd) => Raised();

        public ForegroundWindow GetForeground() => new(0, 0);

        private bool Raised()
        {
            Interlocked.Increment(ref _raiseCalls);
            return true;
        }
    }
}
