using System.ComponentModel;
using System.Text.RegularExpressions;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using MediaStation.Core.Ports;

namespace MediaStation.Core.Tests;

/// <summary>
/// DW-319 (ticket 11.20): the session code of both process hosts is one class (<c>ProcessAppHost</c>). The races of stop, exit and start run against
/// <c>NativeAppHost</c> and <c>MoonlightHost</c> alike, on the fakes of their rigs with the order controlled by the fake clock and the fake
/// processes: <c>ProcessExited</c> goes out at most once per process (DW-58), the stop's exit comes before its <c>CommandCompleted</c>, and the old
/// exit after a new registration is silent. A source test pins the names of the host's <c>warn</c> entries (the move must not rename a logged entry).
/// </summary>
public class HostSessionRaceTests
{
    public static TheoryData<string> Hosts => ["native", "moonlight"];

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task Stop_before_the_exit_reports_one_exit_before_the_completion(string host)
    {
        var world = World.Create(host);
        await world.StartAttached(1);

        world.Port.Stop(new StopApp(2, world.AppId));
        await world.Settled(4);

        Assert.Equal([new ProcessExited(world.AppId), new CommandCompleted(2)], world.Posted.Skip(2));
        Assert.Single(world.Posted, m => m is ProcessExited);
        Assert.DoesNotContain(world.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task Exit_before_the_stop_reports_the_exit_once_and_the_stop_only_completes(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.Exit();
        await world.WaitPosted(3);

        world.Port.Stop(new StopApp(2, world.AppId));
        await world.Settled(4);

        // The exit of a native app carries its code (ticket 2.5); Moonlight reports none here.
        Assert.Equal(new ProcessExited(world.AppId, host == "native" ? 0 : null), world.Posted[2]);
        Assert.Equal(new CommandCompleted(2), world.Posted[3]);
        Assert.Single(world.Posted, m => m is ProcessExited);
        Assert.Equal(2L, Assert.Single(world.Log.Entries, e => e.Msg == "exitAlreadyReported").Data!["cmdId"]);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task Exit_during_the_stop_reports_one_exit_from_the_stop_and_the_watcher_stays_silent(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        world.HoldStops();

        world.Port.Stop(new StopApp(2, world.AppId));
        await world.WaitStopInProgress();
        process.Exit();
        await world.Settled(4);

        Assert.Equal([new ProcessExited(world.AppId), new CommandCompleted(2)], world.Posted.Skip(2));
        Assert.Single(world.Posted, m => m is ProcessExited);
        Assert.DoesNotContain(world.Log.Entries, e => e.Msg == "exitAlreadyReported");
    }

    /// <summary>The stop took its session out of the map, so a start that comes while it runs makes a new session; the old process' exit stays the stop's one fact.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task Start_during_the_stop_makes_a_new_session_and_each_process_reports_one_exit(string host)
    {
        var world = World.Create(host);
        var old = await world.StartAttached(1);
        world.HoldStops();
        world.Port.Stop(new StopApp(2, world.AppId));
        await world.WaitStopInProgress();

        var second = world.Prepare(withWindow: true);
        world.Port.Start(new StartApp(3, world.AppId));
        await world.WaitPosted(4);
        Assert.Contains(new CommandCompleted(3), world.Posted);
        Assert.DoesNotContain(world.Posted.Skip(2), m => m is ProcessExited);

        // The stop gets through its limits and kills the old tree; its exit is reported once, and the new process is untouched.
        await world.AdvanceUntil(() => world.Posted.Any(m => m is CommandCompleted { CmdId: 2 }));
        await world.Settled(6);

        Assert.Single(world.Posted, m => m is ProcessExited);
        Assert.True(world.Posted.ToList().FindIndex(m => m is ProcessExited) < world.Posted.ToList().IndexOf(new CommandCompleted(2)));
        Assert.True(old.HasExited);
        Assert.False(second.HasExited);
        Assert.Equal(0, second.Kills);

        second.Exit();
        await world.Settled(7);
        Assert.Equal(2, world.Posted.Count(m => m is ProcessExited));
    }

    /// <summary>A second start while the first still waits for its window closes the first session: its start fails, its exit stays silent, the second start completes.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_second_start_during_a_start_fails_the_first_and_completes_the_second(string host)
    {
        var world = World.Create(host);
        var first = world.Prepare(withWindow: false);
        world.Port.Start(new StartApp(1, world.AppId));
        await world.WaitLog("appLaunch");

        var second = world.Prepare(withWindow: true);
        world.Port.Start(new StartApp(2, world.AppId));
        await world.AdvanceUntil(() => world.Posted.Count >= 3);
        await world.Settled(3);

        Assert.Equal(new CommandFailed(1, ErrorCode.Unexpected), world.Posted.Single(m => m is CommandFailed));
        Assert.Contains(new AppWindowAttached(world.AppId, second.Id + 1, second.Id, Adopted: false), world.Posted);
        Assert.Contains(new CommandCompleted(2), world.Posted);
        Assert.DoesNotContain(world.Posted, m => m is ProcessExited);
        Assert.True(first.HasExited);
        Assert.False(second.HasExited);
    }

    /// <summary>Ticket 3.5 (DW-320): a Stop that runs while a probe reads the windows: no fact of a window follows the exit.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_stop_during_a_probe_leaves_no_window_fact_after_the_exit(string host)
    {
        var world = World.Create(host);
        await world.StartAttached(1);
        using var read = new ManualResetEventSlim(false);
        world.OnNextWindowRead(() =>
        {
            world.Port.Stop(new StopApp(2, world.AppId));
            TestWait.Until(() => world.Posted.Contains(new CommandCompleted(2)), () => "The stop did not complete.");
            read.Set();
        });

        world.Port.Probe(new ProbeExisting(5, world.AppId));
        Assert.True(read.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken), "the probe did not read the windows");
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal([new ProcessExited(world.AppId), new CommandCompleted(2)], world.Posted.Skip(2));
    }

    /// <summary>Ticket 3.5 (DW-607): the process ends while a probe reads the windows: no fact of a window follows the exit.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task An_exit_during_a_probe_leaves_no_window_fact_after_the_exit(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        using var read = new ManualResetEventSlim(false);
        world.OnNextWindowRead(() =>
        {
            process.Exit();
            TestWait.Until(() => world.Posted.Any(m => m is ProcessExited), () => "The exit was not reported.");
            read.Set();
        });

        world.Port.Probe(new ProbeExisting(5, world.AppId));
        Assert.True(read.Wait(TestWait.HangGuard, TestContext.Current.CancellationToken), "the probe did not read the windows");
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal(3, world.Posted.Count);
        Assert.IsType<ProcessExited>(world.Posted[2]);
    }

    /// <summary>Ticket 3.5 (DW-607): the adopted process ends while a start reads its windows: the start runs a new process.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task An_exit_during_a_start_that_adopts_starts_a_new_process(string host)
    {
        var world = World.Create(host);
        var adopted = await world.Adopt();
        var fresh = world.Prepare(withWindow: true);
        world.OnNextWindowRead(() =>
        {
            adopted.Exit();
            TestWait.Until(() => world.Posted.Any(m => m is ProcessExited), () => "The exit was not reported.");
        });

        world.Port.Start(new StartApp(2, world.AppId));
        await world.AdvanceUntil(() => world.Posted.Contains(new CommandCompleted(2)));
        await Task.Delay(150, TestContext.Current.CancellationToken);

        var afterExit = world.Posted.SkipWhile(m => m is not ProcessExited).Skip(1).ToList();
        Assert.Equal([new AppWindowAttached(world.AppId, fresh.Id + 1, fresh.Id, Adopted: false), new CommandCompleted(2)], afterExit);
        Assert.False(fresh.HasExited);
    }

    /// <summary>Ticket 3.5 (DW-320): a Stop while a start reports the adopted session: the start fails and runs no new process.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_stop_during_a_start_that_adopts_fails_the_start_and_starts_nothing(string host)
    {
        var world = World.Create(host);
        await world.Adopt();
        world.Prepare(withWindow: true);
        world.OnNextWindowRead(() =>
        {
            world.Port.Stop(new StopApp(2, world.AppId));
            TestWait.Until(() => world.Posted.Contains(new CommandCompleted(2)), () => "The stop did not complete.");
        });

        world.Port.Start(new StartApp(3, world.AppId));
        await world.AdvanceUntil(() => world.Posted.Any(m => m is CommandCompleted { CmdId: 3 } or CommandFailed { CmdId: 3 }));
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal([new ProcessExited(world.AppId), new CommandCompleted(2), new CommandFailed(3, ErrorCode.Unexpected)], world.Posted.Skip(1));
        Assert.DoesNotContain(world.Log.Entries, e => e.Msg == "appLaunch");
    }

    /// <summary>Ticket 3.5 review (DW-320): the read of the windows fails after a Stop took the adopted session: the start still runs no new process.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_stop_during_a_start_that_adopts_starts_nothing_when_the_window_read_fails(string host)
    {
        var world = World.Create(host);
        await world.Adopt();
        world.Prepare(withWindow: true);
        world.OnNextWindowRead(() =>
        {
            world.Port.Stop(new StopApp(2, world.AppId));
            TestWait.Until(() => world.Posted.Contains(new CommandCompleted(2)), () => "The stop did not complete.");
            throw new InvalidOperationException("window snapshot failed");
        });

        world.Port.Start(new StartApp(3, world.AppId));
        await world.AdvanceUntil(() => world.Posted.Any(m => m is CommandCompleted { CmdId: 3 } or CommandFailed { CmdId: 3 }));
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Equal([new ProcessExited(world.AppId), new CommandCompleted(2), new CommandFailed(3, ErrorCode.Unexpected)], world.Posted.Skip(1));
        Assert.DoesNotContain(world.Log.Entries, e => e.Msg == "appLaunch");
    }

    /// <summary>Ticket 3.5 (DW-387): a tree kill that throws does not cut the stop short of its facts.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_kill_that_throws_still_ends_the_stop_with_the_exit(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.MakeKillThrow(new AggregateException(new Win32Exception(5)));
        world.HoldStops();

        world.Port.Stop(new StopApp(2, world.AppId));
        await world.AdvanceUntil(() => world.Posted.Any(m => m is CommandCompleted { CmdId: 2 } or CommandFailed { CmdId: 2 }));

        Assert.DoesNotContain(world.Posted, m => m is CommandFailed);
        await world.Settled(4);
        Assert.Equal([new ProcessExited(world.AppId), new CommandCompleted(2)], world.Posted.Skip(2));
    }

    /// <summary>The move of the session code must not rename a logged entry: the <c>warn</c> entries of the hosts are exactly these five.</summary>
    [Fact]
    public void The_warn_entries_of_the_hosts_keep_their_names_and_the_two_start_failures_stay_apart()
    {
        var root = RepoRoot();
        string[] files =
        [
            .. Directory.GetFiles(Path.Combine(root, "src", "MediaStation.App", "Hosts", "Native"), "*.cs"),
            .. Directory.GetFiles(Path.Combine(root, "src", "MediaStation.App", "Hosts", "Moonlight"), "*.cs"),
            Path.Combine(root, "src", "MediaStation.App", "Hosts", "ProcessAppHost.cs"),
            Path.Combine(root, "src", "MediaStation.App", "Hosts", "HostSession.cs"),
            Path.Combine(root, "src", "MediaStation.App", "Hosts", "ProcessTreeStop.cs"),
        ];

        var warns = files
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"\.Warn\(\s*\w+\s*,\s*""(\w+)""").Cast<Match>().Select(m => m.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);

        // The last one is of the Moonlight program port (ticket 3.8).
        Assert.Equal(new HashSet<string> { "nativeStartFailed", "moonlightQuitFailed", "processKillTimedOut", "programElevated", "moonlightProgramStopTimeout" }, warns);
        Assert.Contains("\"nativeStartFailed\"", File.ReadAllText(Path.Combine(root, "src", "MediaStation.App", "Hosts", "Native", "NativeAppHost.cs")));
        Assert.Contains("\"moonlightStartFailed\"", File.ReadAllText(Path.Combine(root, "src", "MediaStation.App", "Hosts", "Moonlight", "MoonlightHost.cs")));
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "MediaStation.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    /// <summary>A started fake process as the race tests see it, whichever rig made it.</summary>
    private sealed record RaceProcess(int Id, Func<bool> HasExitedNow, global::System.Action ExitNow, Func<int> KillsNow, Action<Exception> KillThrowsNow)
    {
        public void MakeKillThrow(Exception failure) => KillThrowsNow(failure);

        public bool HasExited => HasExitedNow();

        public int Kills => KillsNow();

        public void Exit() => ExitNow();
    }

    /// <summary>The common surface of <see cref="NativeAppHostTests.Rig"/> and <see cref="MoonlightHostTests.Rig"/>.</summary>
    private abstract class World
    {
        public abstract string AppId { get; }

        public abstract IAppHostPort Port { get; }

        public abstract IReadOnlyList<IOrchestratorMessage> Posted { get; }

        public abstract RecordingLog Log { get; }

        public abstract RaceProcess Prepare(bool withWindow);

        public abstract Task<RaceProcess> StartAttached(long cmdId);

        /// <summary>A live process of the entry that a probe has adopted.</summary>
        public abstract Task<RaceProcess> Adopt();

        /// <summary>Runs <paramref name="action"/> once, inside the host's next read of the windows.</summary>
        public abstract void OnNextWindowRead(global::System.Action action);

        public abstract Task WaitPosted(int count);

        public abstract Task Settled(int count);

        public abstract Task AdvanceUntil(Func<bool> done);

        public abstract Task WaitLog(string msg);

        /// <summary>The next stop does not end by itself (the window ignores <c>WM_CLOSE</c>, the client ignores <c>quit</c>) until the process exits or the fake clock runs out its limits.</summary>
        public abstract void HoldStops();

        /// <summary>Waits until the stop has marked its session and started to close it.</summary>
        public abstract Task WaitStopInProgress();

        public static World Create(string host) => host == "native" ? new NativeWorld() : new MoonlightWorld();
    }

    private sealed class NativeWorld : World
    {
        private readonly NativeAppHostTests.Rig _rig = new();

        public override string AppId => "plex";

        public override IAppHostPort Port => _rig.Port;

        public override IReadOnlyList<IOrchestratorMessage> Posted => _rig.Posted;

        public override RecordingLog Log => _rig.Log;

        public override RaceProcess Prepare(bool withWindow)
        {
            var process = _rig.Prepare();
            if (withWindow)
            {
                _rig.AddWindow(process.Id);
            }

            return Wrap(process);
        }

        public override async Task<RaceProcess> StartAttached(long cmdId) => Wrap(await _rig.StartAttached(cmdId));

        public override async Task<RaceProcess> Adopt()
        {
            var process = _rig.Adoptable(700);
            _rig.Port.Probe(new ProbeExisting(4, AppId));
            await _rig.WaitPosted(1);
            return Wrap(process);
        }

        public override void OnNextWindowRead(global::System.Action action) => _rig.Windows.OnNextEnumeration(action);

        public override Task WaitPosted(int count) => _rig.WaitPosted(count);

        public override Task Settled(int count) => _rig.Settled(count);

        public override Task AdvanceUntil(Func<bool> done) => _rig.AdvanceUntil(done);

        public override Task WaitLog(string msg) => _rig.WaitLog(msg);

        public override void HoldStops() => _rig.IgnoreClose = true;

        public override async Task WaitStopInProgress()
        {
            await TestWait.UntilAsync(() => _rig.PostedCloses.Count > 0, () => "The stop did not start to close the window.", _rig.WallClock, ct: TestContext.Current.CancellationToken);
        }

        private static RaceProcess Wrap(NativeAppHostTests.FakeProcess process) =>
            new(process.Id, () => process.HasExited, process.Exit, () => process.KillCalls, failure => process.KillThrows = failure);
    }

    private sealed class MoonlightWorld : World
    {
        private readonly MoonlightHostTests.Rig _rig = new();

        public override string AppId => "moonlight-pc";

        public override IAppHostPort Port => _rig.Port;

        public override IReadOnlyList<IOrchestratorMessage> Posted => _rig.Posted;

        public override RecordingLog Log => _rig.Log;

        public override RaceProcess Prepare(bool withWindow)
        {
            var process = _rig.Prepare();
            if (withWindow)
            {
                _rig.Windows.Add(new WindowInfo(process.Id + 1, process.Id, "SDL_app", Visible: true, HasOwner: false));
            }

            return Wrap(process);
        }

        public override async Task<RaceProcess> StartAttached(long cmdId) => Wrap(await _rig.StartAttached(cmdId));

        public override async Task<RaceProcess> Adopt()
        {
            var process = _rig.Client(700);
            _rig.Port.Probe(new ProbeExisting(4, AppId));
            await _rig.WaitPosted(1);
            return Wrap(process);
        }

        public override void OnNextWindowRead(global::System.Action action) => _rig.Windows.OnNextEnumeration(action);

        public override Task WaitPosted(int count) => _rig.WaitPosted(count);

        public override Task Settled(int count) => _rig.Settled(count);

        public override Task AdvanceUntil(Func<bool> done) => _rig.AdvanceUntil(done);

        public override Task WaitLog(string msg) => _rig.WaitLog(msg);

        public override void HoldStops()
        {
            _rig.IgnoreClose = true;
            _rig.QuitRootExitsAfter = null;
        }

        public override Task WaitStopInProgress() => _rig.WaitLog("moonlightQuit");

        private static RaceProcess Wrap(MoonlightHostTests.FakeProcess process) =>
            new(process.Id, () => process.HasExited, process.Exit, () => process.KillCalls, failure => process.KillThrows = failure);
    }
}
