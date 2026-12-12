using System.Collections.Concurrent;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Logging;
using CloseOutcome = MediaStation.Core.Orchestrator.CloseOutcome;
using CloseResolved = MediaStation.Core.Orchestrator.CloseResolved;
using OrchestratorResult = MediaStation.Core.Orchestrator.OrchestratorResult;

namespace MediaStation.Core.Tests;

public partial class BrowserHostTests
{
    // ── Story 6.7: J4 — restart aplikacji Failed jednym OK ────────────────────

    [Theory]
    [InlineData("cdpLost")]
    [InlineData("pageVersionRejected")]
    public async Task J4_restart_from_failed_kills_the_old_tree_and_brings_a_new_root_to_the_foreground(string failure)
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h);
        await pump.Launch();
        await FailLive(h, pump, transports.Last(), failure);
        Assert.Equal(AppLifecycleState.Failed, pump.State);

        var restart = pump.Handle(new RestartApp(AppId));

        Assert.Null(restart.IgnoredIntent);
        Assert.Collection(
            restart.Commands,
            command => Assert.Equal(4242, Assert.IsType<UnmuteProcessTree>(command).RootPid),
            command => Assert.Equal(AppId, Assert.IsType<SendPagePrepareClose>(command).AppId),
            command => Assert.IsType<ScheduleTimer>(command),
            command => Assert.IsType<ScheduleTimer>(command));
        var stop = Assert.Single(pump.Stops);
        var results = await pump.Feed(7);

        // Stop hosta: ProcessExited i CommandCompleted; dokładnie jeden StartApp, potem nowy korzeń na pierwszym planie.
        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(stop.CmdId)], h.Posted.Skip(3).Take(2));
        var start = Assert.Single(results.SelectMany(result => result.Commands).OfType<StartApp>());
        Assert.Equal([new AppWindowAttached(AppId, 0x1235, 4243, Adopted: false), new CommandCompleted(start.CmdId)], h.Posted.Skip(5));
        Assert.Contains(results[2].Commands, command => command is ActivateWindow { Hwnd: 0x1235 });
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
            ],
            pump.States);
        Assert.True(h.Process.HasExited);
        Assert.Equal(1, h.Process.KillCalls);
        Assert.Equal(2, h.Launcher.Starts.Count);
        Assert.False(h.Launcher.Processes[1].HasExited);
        Assert.True(h.ProfileChecks[^1].FirstExited);
        await pump.AssertQuiet();
    }

    [Fact]
    public async Task J4_restart_refused_by_a_held_profile_fails_again_without_a_new_launch()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h);
        await pump.Launch();
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");

        h.ProfileHeld = true;
        pump.Handle(new RestartApp(AppId));
        var results = await pump.Feed(6);

        var start = Assert.Single(results.SelectMany(result => result.Commands).OfType<StartApp>());
        Assert.Equal(new CommandFailed(start.CmdId, ErrorCode.ProfileInUse), h.Posted[5]);
        Assert.Equal("profileInUse", StartFailure(h).Data!["reason"]);
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Failed,
            ],
            pump.States);
        Assert.Single(h.Launcher.Starts);
        Assert.True(h.Process.HasExited);
        await pump.AssertQuiet();
    }

    /// <summary>
    /// Nowy proces restartu ginie. Przed oknem prawdziwy host zgłasza to jako porażkę startu (<c>launcherExited</c>,
    /// bez <see cref="ProcessExited"/>, bo nie ma jeszcze obserwatora wyjścia); po oknie, w trakcie łączenia CDP,
    /// jako <see cref="ProcessExited"/>. Oba fakty kończą się w <c>Failed</c> bez kolejnego uruchomienia.
    /// </summary>
    [Theory]
    [InlineData("beforeWindow")]
    [InlineData("afterWindow")]
    public async Task J4_restarted_process_that_dies_fails_the_tile_without_another_launch(string when)
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        var fresh = FreshTransports(transports);
        Harness? harness = null;
        using var h = harness = new Harness(
            findWindow: when == "beforeWindow"
                ? pid =>
                {
                    if (pid == Window.Pid)
                    {
                        return Window;
                    }

                    // Nowy korzeń restartu kończy się, zanim pokaże okno.
                    harness!.Launcher.Processes.Single(process => process.Id == pid).Exit(3);
                    return null;
                }
                : null,
            connect: when == "beforeWindow"
                ? fresh
                : async (port, token) =>
                {
                    if (transports.IsEmpty)
                    {
                        return await fresh(port, token);
                    }

                    // Drugie łączenie wisi, aż wyjście procesu je anuluje.
                    await Task.Delay(Timeout.InfiniteTimeSpan, token);
                    return null;
                });
        var pump = new J4Pump(h);
        await pump.Launch();
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");

        pump.Handle(new RestartApp(AppId));
        if (when == "beforeWindow")
        {
            await pump.Feed(6);

            Assert.IsType<CommandFailed>(h.Posted[5]);
            var failure = StartFailure(h);
            Assert.Equal("launcherExited", failure.Data!["reason"]);
            Assert.Equal(
                [
                    AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                    AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Failed,
                ],
                pump.States);
        }
        else
        {
            await pump.Feed(6);
            Assert.Equal(new AppWindowAttached(AppId, 0x1235, 4243, Adopted: false), h.Posted[5]);
            h.Launcher.Processes[1].Exit(3);
            var results = await pump.Feed(8);

            Assert.Equal(new ProcessExited(AppId), h.Posted[6]);
            Assert.IsType<CommandFailed>(h.Posted[7]);
            Assert.Contains(results[0].Commands, command => command is ForgetProcessTree { RootPid: 4243 });
            Assert.Contains(results[0].Commands, command => command is ShowShell);
            Assert.Equal(
                [
                    AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                    AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
                    AppLifecycleState.Failed,
                ],
                pump.States);
        }

        Assert.Equal(2, h.Launcher.Starts.Count);
        Assert.True(h.Launcher.Processes[1].HasExited);
        await pump.AssertQuiet();
    }

    [Fact]
    public async Task J4_restarted_app_that_fails_again_hides_behind_the_shell_with_focus_on_its_tile()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h);
        await pump.Launch();
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");
        pump.Handle(new RestartApp(AppId));
        await pump.Feed(7);
        Assert.Equal(AppLifecycleState.Foreground, pump.State);

        var failed = await FailLive(h, pump, transports.Last(), "pageVersionRejected");

        Assert.Equal(new PageVersionRejected(AppId, 2), h.Posted[7]);
        Assert.Contains(failed.Commands, command => command is MuteProcessTree { RootPid: 4243 });
        Assert.Contains(failed.Commands, command => command is MinimizeWindow { Hwnd: 0x1235 });
        Assert.Contains(failed.Commands, command => command is ShowShell);
        Assert.Equal(AppId, failed.Snapshot!.FocusRequest!.Target);
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
                AppLifecycleState.Failed,
            ],
            pump.States);

        // Proces żyje (to J4 „Nie odpowiada”): o zamknięciu zdecyduje dopiero AppMenu.
        Assert.False(h.Launcher.Processes[1].HasExited);
        await pump.AssertQuiet();
    }

    [Fact]
    public async Task J4_three_failed_restarts_never_escalate_and_a_fourth_reaches_the_foreground()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h);
        await pump.Launch();
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");

        for (var i = 0; i < 3; i++)
        {
            var restart = pump.Handle(new RestartApp(AppId));
            Assert.Null(restart.IgnoredIntent);
            Assert.Equal(AppLifecycleState.Stopping, OrchestratorTestSupport.StateOf(restart.Snapshot!, AppId));
            await pump.Feed(pump.Fed + 4);
            Assert.Equal(AppLifecycleState.Foreground, pump.State);

            var failed = await FailLive(h, pump, transports.Last(), "pageVersionRejected");
            var tile = Assert.Single(failed.Snapshot!.Apps, app => app.AppId == AppId);
            Assert.Equal(AppLifecycleState.Failed, tile.State);
        }

        var last = pump.Handle(new RestartApp(AppId));
        Assert.Null(last.IgnoredIntent);
        await pump.Feed(pump.Fed + 4);

        Assert.Equal(AppLifecycleState.Foreground, pump.State);
        Assert.Equal(5, h.Launcher.Starts.Count);
        Assert.Equal([4242, 4243, 4244, 4245, 4246], h.Launcher.Processes.Select(process => process.Id));
        Assert.All(h.Launcher.Processes.Take(4), process =>
        {
            Assert.True(process.HasExited);
            Assert.Equal(1, process.KillCalls);
        });
        Assert.False(h.Launcher.Processes[4].HasExited);
        Assert.Equal(new AppWindowAttached(AppId, 0x1234 + 4, 4246, Adopted: false), h.Posted[^2]);
        AppLifecycleState[] cycle = [AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground];
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                .. cycle, AppLifecycleState.Failed,
                .. cycle, AppLifecycleState.Failed,
                .. cycle, AppLifecycleState.Failed,
                .. cycle,
            ],
            pump.States);
        await pump.AssertQuiet();
    }

    [Fact]
    public async Task J4_close_after_a_failed_restart_kills_the_tree_and_launches_nothing()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h);
        await pump.Launch();
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");
        pump.Handle(new RestartApp(AppId));
        await pump.Feed(7);
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");

        pump.Handle(new CloseApp(AppId));
        var stop = pump.Stops[^1];
        var results = await pump.Feed(10);

        Assert.Equal([new ProcessExited(AppId), new CommandCompleted(stop.CmdId)], h.Posted.Skip(8));
        Assert.DoesNotContain(results.SelectMany(result => result.Commands), command => command is StartApp);
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
                AppLifecycleState.Failed, AppLifecycleState.Stopping, AppLifecycleState.NotRunning,
            ],
            pump.States);
        Assert.True(h.Launcher.Processes[1].HasExited);
        Assert.Equal(1, h.Launcher.Processes[1].KillCalls);
        Assert.Equal(2, h.Launcher.Starts.Count);
        await pump.AssertQuiet();
    }

    /// <summary>
    /// DW-3 na prawdziwym Orchestratorze: proces aplikacji w tle ginie, a <see cref="RestartApp"/> zostaje obsłużony,
    /// zanim <see cref="ProcessExited"/> watchera dotrze do Orchestratora. Fakt watchera domyka stop, Stop hosta daje
    /// tylko <see cref="CommandCompleted"/>, więc restart kończy się nowym korzeniem na pierwszym planie, nie w <c>Failed</c>.
    /// </summary>
    [Fact]
    public async Task Restart_handled_before_the_watchers_exit_reaches_the_orchestrator_brings_a_new_root_to_the_foreground()
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h);
        await pump.Launch();
        pump.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.Equal(AppLifecycleState.Background, pump.State);

        h.Process.Exit(0);
        await h.WaitPosted(3);
        Assert.Equal(new ProcessExited(AppId), h.Posted[2]);

        var restart = pump.Handle(new RestartApp(AppId));
        Assert.Null(restart.IgnoredIntent);
        var stop = Assert.Single(pump.Stops);

        // Wynik Stopu hosta przed podaniem faktu watchera: dopiero ten fakt zleca hostowi nowy start.
        await h.WaitPosted(4);
        var results = await pump.Feed(6);

        var start = Assert.Single(results.SelectMany(result => result.Commands).OfType<StartApp>());
        Assert.Equal(
            [
                new ProcessExited(AppId), new CommandCompleted(stop.CmdId),
                new AppWindowAttached(AppId, 0x1235, 4243, Adopted: false), new CommandCompleted(start.CmdId),
            ],
            h.Posted.Skip(2));
        Assert.Equal(stop.CmdId, Convert.ToInt64((await h.WaitLog("exitAlreadyReported")).Data!["cmdId"]));
        Assert.Contains(results[2].Commands, command => command is ActivateWindow { Hwnd: 0x1235 });
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Background,
                AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
            ],
            pump.States);
        Assert.Equal(2, h.Launcher.Starts.Count);
        Assert.False(h.Launcher.Processes[1].HasExited);
        await pump.AssertQuiet();
    }

    // ── Story 6.8: DW-4 — spóźnione okno po timeoucie Starting ────────────────

    /// <summary>
    /// Okno prawdziwego hosta pojawia się po <see cref="TimerElapsed"/> Orchestratora (<c>startingTimeout</c> 5 s):
    /// kompensacja (wyciszenie, minimalizacja, shell) bez wyjścia z <c>Failed</c>, spóźniony wynik startu jest
    /// ignorowany, a Restart zabija drzewo i uruchamia nowy korzeń na pierwszym planie.
    /// </summary>
    [Fact]
    public async Task Window_after_the_orchestrators_start_timeout_is_hidden_and_restart_relaunches()
    {
        var windowUp = false;
        var polls = 0;
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(
            findWindow: pid =>
            {
                Interlocked.Increment(ref polls);
                return Volatile.Read(ref windowUp) ? Window with { Hwnd = Window.Hwnd + pid - Window.Pid, Pid = pid } : null;
            },
            connect: FreshTransports(transports));
        var config = OrchestratorTestSupport.TwoApps() with { Settings = new Settings { StartingTimeout = 5 } };
        var pump = new J4Pump(h, OrchestratorTestSupport.StartedWith(config).Orchestrator);

        var launch = pump.Handle(new LaunchApp(AppId));
        var start = Assert.Single(launch.Commands.OfType<StartApp>());
        var timer = Assert.Single(launch.Commands.OfType<ScheduleTimer>());
        Assert.Equal(OrchestratorTestSupport.T0.AddSeconds(5), timer.Due);
        await Eventually(() => Volatile.Read(ref polls) >= 1);
        pump.Handle(new TimerElapsed(timer.TimerId));
        Assert.Equal(AppLifecycleState.Failed, pump.State);

        Volatile.Write(ref windowUp, true);
        for (var i = 0; i < 40 && h.Posted.Count == 0; i++)
        {
            // A step of fake time only counts when the host has registered its poll delay for it, so how fast the thread pool is cannot use up the 40 steps (DW-463).
            var next = h.Time.GetUtcNow() + TestWait.FakeStep;
            await Eventually(() => h.Posted.Count > 0 || h.Time.HasTimerDueAt(next));
            h.Time.Advance(TestWait.FakeStep);
        }

        var attached = Assert.Single(await pump.Feed(1));
        Assert.Equal(new AppWindowAttached(AppId, 0x1234, 4242, Adopted: false), h.Posted[0]);
        Assert.Collection(
            attached.Commands,
            command => Assert.Equal(4242, Assert.IsType<MuteProcessTree>(command).RootPid),
            command => Assert.Equal(0x1234, Assert.IsType<MinimizeWindow>(command).Hwnd),
            command => Assert.IsType<ShowShell>(command));
        Assert.Null(attached.Snapshot);

        var late = Assert.Single(await pump.Feed(2));
        Assert.Equal(new CommandCompleted(start.CmdId), h.Posted[1]);
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);

        var restart = pump.Handle(new RestartApp(AppId));
        Assert.Null(restart.IgnoredIntent);
        Assert.Collection(
            restart.Commands,
            command => Assert.Equal(4242, Assert.IsType<UnmuteProcessTree>(command).RootPid),
            command => Assert.Equal(AppId, Assert.IsType<SendPagePrepareClose>(command).AppId),
            command => Assert.IsType<ScheduleTimer>(command),
            command => Assert.IsType<ScheduleTimer>(command));
        var stop = Assert.Single(pump.Stops);
        var results = await pump.Feed(6);

        var restarted = Assert.Single(results.SelectMany(result => result.Commands).OfType<StartApp>());
        Assert.Equal(
            [
                new ProcessExited(AppId), new CommandCompleted(stop.CmdId),
                new AppWindowAttached(AppId, 0x1235, 4243, Adopted: false), new CommandCompleted(restarted.CmdId),
            ],
            h.Posted.Skip(2));
        Assert.Contains(results[0].Commands, command => command is ForgetProcessTree { RootPid: 4242 });
        Assert.Contains(results[2].Commands, command => command is ActivateWindow { Hwnd: 0x1235 });
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Failed, AppLifecycleState.Stopping,
                AppLifecycleState.Starting, AppLifecycleState.Foreground,
            ],
            pump.States);
        Assert.True(h.Process.HasExited);
        Assert.Equal(1, h.Process.KillCalls);
        Assert.Equal(2, h.Launcher.Starts.Count);
        await pump.AssertQuiet();
    }

    // ── Ticket 12.7: prepareClose from Failed without a live page ─────────────

    /// <summary>
    /// Close or restart from <c>Failed</c> on the real host (S42: the process died; a live failure with the channel gone; a page
    /// with a foreign version): <c>prepareClose</c> carries <c>AppFailed</c>, so the host's <c>pagePrepareCloseDropped</c> is
    /// <c>info</c> with the named reason, the Event is the same as before, and the stop goes the usual way (AD-14).
    /// </summary>
    [Theory]
    [InlineData("processExited", "noSession", true)]
    [InlineData("processExited", "noSession", false)]
    [InlineData("cdpLost", "noChannel", true)]
    [InlineData("cdpLost", "noChannel", false)]
    [InlineData("pageVersionRejected", "version", true)]
    public async Task J4_close_or_restart_from_failed_logs_the_dropped_prepare_close_as_info(string failure, string reason, bool restart)
    {
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h) { RealPrepareClose = true };
        await pump.Launch();
        if (failure == "processExited")
        {
            h.Process.Exit(0);
            await pump.Feed(3);
            Assert.Equal(new ProcessExited(AppId), h.Posted[2]);
        }
        else
        {
            await FailLive(h, pump, transports.Last(), failure);
            transports.Last().EvaluateResult = """{"result":{"type":"string","value":"version"}}""";
        }

        Assert.Equal(AppLifecycleState.Failed, pump.State);
        var failedAt = pump.Fed;

        pump.Handle(restart ? new RestartApp(AppId) : new CloseApp(AppId));
        var prepare = Assert.Single(pump.Prepares);
        Assert.True(prepare.AppFailed);
        var dropped = await WaitPrepareCloseDropped(h, prepare.CmdId);
        var target = restart ? AppLifecycleState.Foreground : AppLifecycleState.NotRunning;
        await FeedUntil(h, pump, target);

        Assert.Equal(reason, DropReason(dropped));
        Assert.Equal(LogLevel.Info, dropped.Level);
        Assert.Equal(new PagePrepareCloseDropped(AppId, prepare.CmdId, reason), h.Posted[failedAt]);
        Assert.Equal(target, pump.State);
        Assert.Equal(restart ? 2 : 1, h.Launcher.Starts.Count);
        Assert.Single(pump.Stops);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pagePrepareCloseDropped" && e.Level != LogLevel.Info);
        await pump.AssertQuiet();
    }

    /// <summary>
    /// Step P3 of <c>check-browserhost-restart</c> without the live browser: the restarted page is rejected again (a foreign major
    /// version), and <c>CloseApp</c> from <c>Failed</c> gives failed>stopping>notRunning. The real host drops <c>prepareClose</c> with
    /// reason <c>version</c> on <c>info</c> (AD-14), the Orchestrator resolves the close as <c>dropped</c> with that reason, the
    /// tree is killed and nothing starts again.
    /// </summary>
    [Fact]
    public async Task J4_close_after_a_failed_restart_on_a_rejected_version_drops_prepare_close_with_reason_version_as_info()
    {
        const string VersionAnswer = """{"result":{"type":"string","value":"version"}}""";
        var transports = new ConcurrentQueue<FakeTransport>();
        using var h = new Harness(connect: FreshTransports(transports));
        var pump = new J4Pump(h) { RealPrepareClose = true };
        await pump.Launch();
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");
        transports.Last().EvaluateResult = VersionAnswer;

        pump.Handle(new RestartApp(AppId));
        await WaitPrepareCloseDropped(h, Assert.Single(pump.Prepares).CmdId);
        await FeedUntil(h, pump, AppLifecycleState.Foreground);
        await FailLive(h, pump, transports.Last(), "pageVersionRejected");
        transports.Last().EvaluateResult = VersionAnswer;
        var failedAt = pump.Fed;

        pump.Handle(new CloseApp(AppId));
        Assert.Equal(2, pump.Prepares.Count);
        var prepare = pump.Prepares[^1];
        Assert.True(prepare.AppFailed);
        var dropped = await WaitPrepareCloseDropped(h, prepare.CmdId);
        await FeedUntil(h, pump, AppLifecycleState.NotRunning);

        Assert.Equal("version", DropReason(dropped));
        Assert.Equal(LogLevel.Info, dropped.Level);
        Assert.Equal(new PagePrepareCloseDropped(AppId, prepare.CmdId, "version"), h.Posted[failedAt]);
        Assert.Equal(new CloseResolved(AppId, prepare.CmdId, CloseOutcome.Dropped, "version", AppFailed: true), pump.Closes[^1]);
        Assert.Equal(
            [
                AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Failed,
                AppLifecycleState.Stopping, AppLifecycleState.Starting, AppLifecycleState.Foreground,
                AppLifecycleState.Failed, AppLifecycleState.Stopping, AppLifecycleState.NotRunning,
            ],
            pump.States);
        Assert.True(h.Process.HasExited);
        Assert.True(h.Launcher.Processes[1].HasExited);
        Assert.Equal(1, h.Launcher.Processes[1].KillCalls);
        Assert.Equal(2, h.Launcher.Starts.Count);
        Assert.DoesNotContain(h.Log.Entries, e => e.Msg == "pagePrepareCloseDropped" && e.Level != LogLevel.Info);
        await pump.AssertQuiet();
    }

    /// <summary>
    /// Feeds host facts until the tile reaches <paramref name="target"/>, then the closing <see cref="CommandCompleted"/> of the
    /// last command (stop or start) when it comes after the fact that changed the state.
    /// </summary>
    private static async Task FeedUntil(Harness h, J4Pump pump, AppLifecycleState target)
    {
        for (var i = 0; i < 10 && pump.State != target; i++)
        {
            await pump.Feed(pump.Fed + 1);
        }

        if (h.Posted[pump.Fed - 1] is not CommandCompleted)
        {
            await pump.Feed(pump.Fed + 1);
            Assert.IsType<CommandCompleted>(h.Posted[pump.Fed - 1]);
        }
    }

    /// <summary>
    /// Awaria żywej sesji (proces zostaje): zerwane CDP bez powrotu aż do terminu reconnectu (<see cref="CdpLost"/>)
    /// albo <c>hello</c> z innym major <c>v</c> (<see cref="PageVersionRejected"/>). Zwraca wynik Orchestratora dla faktu.
    /// </summary>
    private static async Task<OrchestratorResult> FailLive(Harness h, J4Pump pump, FakeTransport transport, string failure)
    {
        var posted = pump.Fed;
        if (failure == "cdpLost")
        {
            var attempts = h.ReconnectAttempts;
            var closedAt = await Drop(h, transport);
            var schedule = NeverBackScheduleMs;
            for (var i = 0; i < schedule.Length; i++)
            {
                await StepToAttempt(h, closedAt, schedule[i], attempts + i + 1);
            }

            h.Time.Advance(closedAt.AddSeconds(30) - h.Time.GetUtcNow());
        }
        else
        {
            transport.PushBinding("__msBridge", HelloV2);
        }

        var results = await pump.Feed(posted + 1);
        Assert.Equal(failure == "cdpLost" ? new CdpLost(AppId) : (IOrchestratorMessage)new PageVersionRejected(AppId, 2), h.Posted[posted]);
        Assert.Equal(AppLifecycleState.Failed, pump.State);
        return Assert.Single(results);
    }
}
