using System.ComponentModel;
using System.Text.RegularExpressions;
using MediaStation.App.Platform.Window;
using MediaStation.Core.Config;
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

    /// <summary>Ticket 2.12 (BUG-08): the hosts of the tests of a stop that cannot end: the program, the Moonlight stream and Moonlight in app mode.</summary>
    public static TheoryData<string> AllHosts => ["native", "moonlight", "moonlight-app"];

    public static TheoryData<string, string> Survivors()
    {
        var data = new TheoryData<string, string>();
        foreach (var host in new[] { "native", "moonlight", "moonlight-app" })
        {
            data.Add(host, "timeout");
            data.Add(host, "refused");
            data.Add(host, "unreadable");
        }

        return data;
    }

    public static TheoryData<string, bool> OwnAndAdopted()
    {
        var data = new TheoryData<string, bool>();
        foreach (var host in new[] { "native", "moonlight", "moonlight-app" })
        {
            data.Add(host, false);
            data.Add(host, true);
        }

        return data;
    }

    /// <summary>Ticket 2.12 (BUG-01, BUG-02): the program survives its stop: the stop fails, and no end of the process is reported.</summary>
    [Theory]
    [MemberData(nameof(Survivors))]
    public async Task A_stop_that_the_process_survives_fails_and_reports_no_exit(string host, string how)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.SurviveKill();
        if (how == "refused")
        {
            process.MakeKillThrow(new AggregateException(new Win32Exception(5)));
        }
        else if (how == "unreadable")
        {
            process.MakeWaitThrow();
        }

        world.HoldStops();

        Assert.Equal(new CommandFailed(2, ErrorCode.Unexpected), await StopAndWait(world, 2));
        await world.Settled(3);

        Assert.DoesNotContain(world.Posted, m => m is ProcessExited);
        Assert.DoesNotContain(world.Log.Entries, e => e.Msg is "appStopped" or "processExited");
        var entry = Assert.Single(world.Log.Entries, e => e.Msg == "appStopFailed");
        Assert.Equal((LogLevel.Info, world.AppId, 2L, process.Id), (entry.Level, entry.Data!["appId"], entry.Data["cmdId"], entry.Data["pid"]));
        Assert.Equal(how == "unreadable" ? 0 : 1, world.Log.Entries.Count(e => e.Msg == "processKillTimedOut" && e.Level == LogLevel.Warn));
    }

    /// <summary>Ticket 2.12 (BUG-04): the host keeps the process, so a second stop kills the same tree again and fails again.</summary>
    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task A_second_stop_kills_the_same_process_again_and_fails_again(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.SurviveKill();
        world.HoldStops();

        Assert.Equal(new CommandFailed(2, ErrorCode.Unexpected), await StopAndWait(world, 2));
        Assert.Equal(new CommandFailed(3, ErrorCode.Unexpected), await StopAndWait(world, 3));
        await world.Settled(4);

        Assert.Equal(2, process.Kills);
        Assert.DoesNotContain(world.Posted, m => m is ProcessExited);
    }

    /// <summary>Ticket 2.12 (BUG-06): after a failed stop a start runs no second process, for the own session and for an adopted one.</summary>
    [Theory]
    [MemberData(nameof(OwnAndAdopted))]
    public async Task A_start_after_a_failed_stop_starts_no_second_process(string host, bool adopted)
    {
        var world = World.Create(host);
        var process = adopted ? await world.Adopt() : await world.StartAttached(1);
        var before = world.Posted.Count;
        process.SurviveKill();
        world.HoldStops();
        Assert.Equal(new CommandFailed(2, ErrorCode.Unexpected), await StopAndWait(world, 2));

        var second = world.Prepare(withWindow: true);
        world.Port.Start(new StartApp(3, world.AppId));
        await world.AdvanceUntil(() => Answered(world, 3));

        Assert.Contains(new CommandFailed(3, ErrorCode.Unexpected), world.Posted);
        await world.Settled(before + 2);
        Assert.Equal(adopted ? 0 : 1, world.Log.Entries.Count(e => e.Msg == "appLaunch"));
        Assert.DoesNotContain(world.Posted, m => m is ProcessExited || (m is AppWindowAttached attached && attached.RootPid == second.Id));
        Assert.Equal(0, second.Kills);
        Assert.Equal(adopted ? 1 : 2, process.Kills);
        var failure = Assert.Single(world.Log.Entries, e => e.Msg == world.StartFailedEntry);
        Assert.Equal(adopted ? "stoppedDuringStart" : "previousStillRuns", failure.Data!["reason"]);
    }

    /// <summary>Ticket 2.12 (BUG-06): when the kept process can be closed again, the start goes on with a new process, and the old exit stays silent.</summary>
    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task A_start_after_a_failed_stop_goes_on_when_the_process_can_be_closed_now(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.SurviveKill();
        world.HoldStops();
        Assert.Equal(new CommandFailed(2, ErrorCode.Unexpected), await StopAndWait(world, 2));

        process.DieOnKill();
        var second = world.Prepare(withWindow: true);
        world.Port.Start(new StartApp(3, world.AppId));
        await world.AdvanceUntil(() => Answered(world, 3));

        Assert.Contains(new CommandCompleted(3), world.Posted);
        await world.Settled(5);
        Assert.True(process.HasExited);
        Assert.False(second.HasExited);
        Assert.DoesNotContain(world.Posted, m => m is ProcessExited);
    }

    /// <summary>Ticket 2.12 (BUG-06): a second start whose close of the live session fails starts nothing, and the host keeps the first process.</summary>
    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task A_start_whose_previous_process_survives_the_close_starts_nothing(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.SurviveKill();
        world.HoldStops();

        var second = world.Prepare(withWindow: true);
        world.Port.Start(new StartApp(2, world.AppId));
        await world.AdvanceUntil(() => Answered(world, 2));

        Assert.Contains(new CommandFailed(2, ErrorCode.Unexpected), world.Posted);
        await world.Settled(3);
        Assert.Single(world.Log.Entries, e => e.Msg == "appLaunch");
        Assert.Equal(0, second.Kills);
        Assert.Equal("previousStillRuns", Assert.Single(world.Log.Entries, e => e.Msg == world.StartFailedEntry).Data!["reason"]);

        // The host still has the first process: its end is reported, once.
        process.Exit();
        await world.WaitPosted(4);
        await world.Settled(4);
        Assert.IsType<ProcessExited>(world.Posted[3]);
    }

    /// <summary>Ticket 2.12 (BUG-07): the process ends after its failed stop: the host reports that exit, once.</summary>
    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task A_process_that_ends_after_a_failed_stop_reports_one_exit(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.SurviveKill();
        world.HoldStops();
        Assert.Equal(new CommandFailed(2, ErrorCode.Unexpected), await StopAndWait(world, 2));

        process.Exit();
        await world.WaitPosted(4);
        await world.Settled(4);

        // The exit of a native app and of a client in app mode carries its code; a stream client reports none.
        Assert.Equal(new ProcessExited(world.AppId, host == "moonlight" ? null : 0), world.Posted[3]);
        Assert.Equal("exit", Assert.Single(world.Log.Entries, e => e.Msg == "processExited").Data!["cause"]);
    }

    /// <summary>Ticket 2.12 (BUG-07): a stop that comes after that late exit has nothing to close.</summary>
    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task A_stop_after_the_late_exit_only_completes(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.SurviveKill();
        world.HoldStops();
        Assert.Equal(new CommandFailed(2, ErrorCode.Unexpected), await StopAndWait(world, 2));
        process.Exit();
        await world.WaitPosted(4);

        Assert.Equal(new CommandCompleted(3), await StopAndWait(world, 3));
        await world.Settled(5);

        Assert.Single(world.Posted, m => m is ProcessExited);
        Assert.Equal(3L, Assert.Single(world.Log.Entries, e => e.Msg == "exitAlreadyReported").Data!["cmdId"]);
    }

    /// <summary>Ticket 2.12 (BUG-09): Windows refuses a part of the tree, but the root ends: the stop reports the exit as before.</summary>
    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task A_kill_that_throws_while_the_root_ends_reports_the_exit(string host)
    {
        var world = World.Create(host);
        var process = await world.StartAttached(1);
        process.MakeKillThrow(new AggregateException(new Win32Exception(5)));
        world.HoldStops();

        world.Port.Stop(new StopApp(2, world.AppId));
        await world.AdvanceUntil(() => process.Kills == 1);
        process.Exit();
        await world.AdvanceUntil(() => Answered(world, 2));

        await world.Settled(4);
        Assert.Equal([new ProcessExited(world.AppId), new CommandCompleted(2)], world.Posted.Skip(2));
    }

    /// <summary>
    /// Ticket 2.12 review: a stop fails while the start of the same process still runs. The start gives up and does not remove the session that the host
    /// kept, so the next stop still finds the process and fails.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllHosts))]
    public async Task A_start_that_a_failed_stop_ended_leaves_the_kept_process_to_the_next_stop(string host)
    {
        var world = World.Create(host);
        var process = world.Prepare(withWindow: true);
        process.SurviveKill();
        world.HoldStops();
        world.OnNextWindowRead(() =>
        {
            world.Port.Stop(new StopApp(2, world.AppId));
            TestWait.Until(() => Answered(world, 2), () => "The stop did not answer.");
        });

        world.Port.Start(new StartApp(1, world.AppId));
        await world.AdvanceUntil(() => Answered(world, 1));

        Assert.Contains(new CommandFailed(2, ErrorCode.Unexpected), world.Posted);
        Assert.Contains(new CommandFailed(1, ErrorCode.Unexpected), world.Posted);
        Assert.Equal("stoppedDuringStart", Assert.Single(world.Log.Entries, e => e.Msg == world.StartFailedEntry).Data!["reason"]);
        Assert.Equal(new CommandFailed(3, ErrorCode.Unexpected), await StopAndWait(world, 3));
        Assert.DoesNotContain(world.Posted, m => m is ProcessExited);
    }

    /// <summary>Ticket 2.12 review: a start made a new session during a stop that then fails: the new session keeps its place, and the next stop ends its process.</summary>
    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_failed_stop_does_not_replace_the_session_of_a_newer_start(string host)
    {
        var world = World.Create(host);
        var old = await world.StartAttached(1);
        old.SurviveKill();
        world.HoldStops();
        world.Port.Stop(new StopApp(2, world.AppId));
        await world.WaitStopInProgress();

        var second = world.Prepare(withWindow: true);
        world.Port.Start(new StartApp(3, world.AppId));
        await world.AdvanceUntil(() => Answered(world, 3) && Answered(world, 2));
        Assert.Contains(new CommandCompleted(3), world.Posted);
        Assert.Contains(new CommandFailed(2, ErrorCode.Unexpected), world.Posted);
        Assert.False(second.HasExited);

        Assert.Equal(new CommandCompleted(4), await StopAndWait(world, 4));

        Assert.True(second.HasExited);
        Assert.Equal(1, old.Kills);
        Assert.Single(world.Posted, m => m is ProcessExited);
    }

    private static bool Answered(World world, long cmdId) => world.Posted.Any(m => IsAnswer(m, cmdId));

    private static bool IsAnswer(IOrchestratorMessage message, long cmdId) =>
        (message is CommandCompleted completed && completed.CmdId == cmdId) || (message is CommandFailed failed && failed.CmdId == cmdId);

    /// <summary>Stops the app and returns the answer of that stop.</summary>
    private static async Task<IOrchestratorMessage> StopAndWait(World world, long cmdId)
    {
        world.Port.Stop(new StopApp(cmdId, world.AppId));
        await world.AdvanceUntil(() => Answered(world, cmdId));
        return world.Posted.Single(m => IsAnswer(m, cmdId));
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
    private sealed record RaceProcess(
        int Id,
        Func<bool> HasExitedNow,
        global::System.Action ExitNow,
        Func<int> KillsNow,
        Action<Exception> KillThrowsNow,
        Action<bool> IgnoreKillNow,
        global::System.Action WaitThrowsNow)
    {
        public void MakeKillThrow(Exception failure) => KillThrowsNow(failure);

        /// <summary>Neither the tree kill nor the close of the main window ends the process any more.</summary>
        public void SurviveKill() => IgnoreKillNow(true);

        public void DieOnKill() => IgnoreKillNow(false);

        /// <summary>A wait with a limit throws, so the stop cannot see whether the process ended.</summary>
        public void MakeWaitThrow() => WaitThrowsNow();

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

        /// <summary>The name of the host's log entry of a failed start.</summary>
        public abstract string StartFailedEntry { get; }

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

        public static World Create(string host) => host == "native" ? new NativeWorld() : new MoonlightWorld(appMode: host == "moonlight-app");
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

        public override string StartFailedEntry => "nativeStartFailed";

        private static RaceProcess Wrap(NativeAppHostTests.FakeProcess process) => new(
            process.Id,
            () => process.HasExited,
            process.Exit,
            () => process.KillCalls,
            failure => process.KillThrows = failure,
            ignore => process.IgnoreKill = process.IgnoreMainClose = ignore,
            () => process.ThrowOnTimedWait = true);
    }

    private sealed class MoonlightWorld(bool appMode) : World
    {
        private readonly MoonlightHostTests.Rig _rig =
            new(entry: appMode ? new MoonlightApp("moonlight-pc", AppCategory.Game, "Moonlight", "moonlight.png") : null);

        public override string AppId => "moonlight-pc";

        public override string StartFailedEntry => "moonlightStartFailed";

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
            // In app mode the client runs with no arguments.
            var process = _rig.Client(700, commandLine: appMode ? @"""C:\Program Files\Moonlight Game Streaming\Moonlight.exe""" : null);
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

        private static RaceProcess Wrap(MoonlightHostTests.FakeProcess process) => new(
            process.Id,
            () => process.HasExited,
            process.Exit,
            () => process.KillCalls,
            failure => process.KillThrows = failure,
            ignore => process.IgnoreKill = process.IgnoreMainClose = ignore,
            () => process.ThrowOnTimedWait = true);
    }
}
