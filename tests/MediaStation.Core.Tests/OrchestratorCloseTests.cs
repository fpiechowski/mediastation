using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Zamknięcie aplikacji <c>web</c> (AD-7, AD-14): od razu <c>Stopping</c>, <c>unmute</c>, <c>prepareClose</c> i termin 3 s, a <c>StopApp</c> po pierwszym z wyników.
/// Wiersze macierzy planu wpisu 19: ścieżki Orchestratora. Kontrakt hosta jest w <c>BrowserHostTests.Transport</c>, a strona w <c>close.test.ts</c>.
/// </summary>
public class OrchestratorCloseTests
{
    private static SendPagePrepareClose PrepareOf(OrchestratorResult result) => Assert.Single(result.Commands.OfType<SendPagePrepareClose>());

    private static ScheduleTimer DeadlineOf(OrchestratorResult result) => Assert.Single(result.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == "close");

    private static ScheduleTimer StopTimeoutOf(OrchestratorResult result) => Assert.Single(result.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == "netflix");

    private static (CoreOrchestrator Orchestrator, OrchestratorResult Decision) Closing(bool restart = false, LoadedConfig? config = null, TimeProvider? time = null)
    {
        var orchestrator = new CoreOrchestrator(config ?? TwoApps(), time ?? new FakeTimeProvider(T0));
        orchestrator.Handle(new OrchestratorStarted());
        Background(orchestrator, "netflix");
        return (orchestrator, orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix")));
    }

    private static AppLifecycleState StateNow(CoreOrchestrator orchestrator) =>
        StateOf(Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot), "netflix");

    private static void AssertReleased(OrchestratorResult result, OrchestratorResult decision)
    {
        Assert.Collection(
            result.Commands,
            command => Assert.Equal("netflix", Assert.IsType<StopApp>(command).AppId),
            command => Assert.Equal(DeadlineOf(decision).TimerId, Assert.IsType<CancelTimer>(command).TimerId));
        Assert.Null(result.Snapshot);
    }

    private static void AssertResolved(OrchestratorResult result, long cmdId, CloseOutcome outcome, string? reason = null, bool appFailed = false) =>
        Assert.Equal(new CloseResolved("netflix", cmdId, outcome, reason, appFailed), result.CloseResolved);

    /// <summary>The <c>netflix</c> tile in <c>Failed</c>: from the foreground after <see cref="CdpLost"/> (the process lives) or after <see cref="ProcessExited"/> (S42).</summary>
    private static CoreOrchestrator FailedBy(string fact)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        orchestrator.Handle(fact == "processExited" ? new ProcessExited("netflix") : new CdpLost("netflix"));
        Assert.Equal(AppLifecycleState.Failed, StateNow(orchestrator));
        return orchestrator;
    }

    private static void AssertStale(OrchestratorResult result, long cmdId, string? reason = null)
    {
        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        AssertResolved(result, cmdId, CloseOutcome.StaleAnswer, reason);
    }

    // ── Decyzja ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Decision_gives_unmute_prepare_deadline_and_stop_timeout_in_that_order_with_stopping_and_without_stop(bool restart)
    {
        var (_, decision) = Closing(restart);

        Assert.Collection(
            decision.Commands,
            command => Assert.Equal(4321, Assert.IsType<UnmuteProcessTree>(command).RootPid),
            command => Assert.Equal("netflix", Assert.IsType<SendPagePrepareClose>(command).AppId),
            command =>
            {
                var deadline = Assert.IsType<ScheduleTimer>(command);
                Assert.Equal("close", deadline.Owner);
                Assert.Equal(T0.AddSeconds(3), deadline.Due);
            },
            command =>
            {
                var timeout = Assert.IsType<ScheduleTimer>(command);
                Assert.Equal("netflix", timeout.Owner);
                Assert.Equal(T0.AddSeconds(45), timeout.Due);
            });
        Assert.Equal(AppLifecycleState.Stopping, StateOf(decision.Snapshot!, "netflix"));
        Assert.Null(decision.CloseResolved);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Native_and_moonlight_stop_in_the_decision_step_without_the_page(bool restart)
    {
        foreach (var (config, appId) in new[] { (TwoApps(), "plex"), (WebAndMoonlight(), "moonlight-pc") })
        {
            var (orchestrator, _) = StartedWith(config);
            Background(orchestrator, appId);

            var decision = orchestrator.Handle(restart ? new RestartApp(appId) : new CloseApp(appId));

            Assert.Equal([typeof(UnmuteProcessTree), typeof(StopApp), typeof(ScheduleTimer)], decision.Commands.Select(command => command.GetType()));
            Assert.Equal(appId, Assert.IsType<ScheduleTimer>(decision.Commands[2]).Owner);
            Assert.Null(decision.CloseResolved);
        }
    }

    // ── Wynik strony ──────────────────────────────────────────────────────────

    [Fact]
    public void Close_ready_releases_the_stop_then_cancels_the_deadline_and_the_stop_finishes_not_running()
    {
        var (orchestrator, decision) = Closing();
        var prepare = PrepareOf(decision);

        var released = orchestrator.Handle(new PageCloseReady("netflix", prepare.CmdId));

        AssertReleased(released, decision);
        AssertResolved(released, prepare.CmdId, CloseOutcome.Ready);

        var stopped = orchestrator.Handle(new CommandCompleted(released.Commands[0].CmdId));

        Assert.Equal(AppLifecycleState.NotRunning, StateOf(stopped.Snapshot!, "netflix"));
        Assert.Contains(stopped.Commands, command => command is CancelTimer cancel && cancel.TimerId == StopTimeoutOf(decision).TimerId);
        Assert.DoesNotContain(stopped.Commands, command => command is CancelTimer cancel && cancel.TimerId == DeadlineOf(decision).TimerId);
    }

    [Fact]
    public void Restart_uses_the_stop_cmd_id_from_the_decision_and_starts_after_the_released_stop()
    {
        var (orchestrator, decision) = Closing(restart: true);

        var released = orchestrator.Handle(new PageCloseReady("netflix", PrepareOf(decision).CmdId));
        var stopped = orchestrator.Handle(new CommandCompleted(Assert.IsType<StopApp>(released.Commands[0]).CmdId));

        Assert.Single(stopped.Commands.OfType<StartApp>());
        Assert.Equal(AppLifecycleState.Starting, StateOf(stopped.Snapshot!, "netflix"));
        var attached = orchestrator.Handle(new AppWindowAttached("netflix", 0x99, 7, Adopted: false));
        Assert.Contains(attached.Commands, command => command is ActivateWindow { Hwnd: 0x99 });
    }

    [Fact]
    public void Home_in_the_wait_wins_like_today_and_the_restarted_window_only_gets_compensation()
    {
        var (orchestrator, decision) = Closing(restart: true);

        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 3));
        Assert.IsType<ShowShell>(Assert.Single(home.Commands));

        var released = orchestrator.Handle(new PageCloseReady("netflix", PrepareOf(decision).CmdId));
        AssertReleased(released, decision);
        orchestrator.Handle(new CommandCompleted(released.Commands[0].CmdId));
        var attached = orchestrator.Handle(new AppWindowAttached("netflix", 0x99, 7, Adopted: false));

        Assert.DoesNotContain(attached.Commands, command => command is ActivateWindow);
        Assert.Contains(attached.Commands, command => command is MinimizeWindow { Hwnd: 0x99 });
    }

    [Theory]
    [InlineData("noSession")]
    [InlineData("noChannel")]
    [InlineData("sendFailed")]
    [InlineData("noRuntime")]
    [InlineData("error")]
    [InlineData("unhandled")]
    [InlineData("exception")]
    public void Failed_delivery_releases_the_stop_at_once_with_its_reason(string reason)
    {
        var (orchestrator, decision) = Closing();
        var prepare = PrepareOf(decision);

        var released = orchestrator.Handle(new PagePrepareCloseDropped("netflix", prepare.CmdId, reason));

        AssertReleased(released, decision);
        AssertResolved(released, prepare.CmdId, CloseOutcome.Dropped, reason);
    }

    [Theory]
    [InlineData("cdpLost")]
    [InlineData("pageVersionRejected")]
    public void Cdp_failure_in_the_wait_releases_the_stop_without_failed(string fact)
    {
        var (orchestrator, decision) = Closing();
        var prepare = PrepareOf(decision);
        Event failure = fact == "cdpLost" ? new CdpLost("netflix") : new PageVersionRejected("netflix", 2);

        var released = orchestrator.Handle(failure);

        AssertReleased(released, decision);
        AssertResolved(released, prepare.CmdId, CloseOutcome.Dropped, "cdpLost");
        Assert.Equal(AppLifecycleState.Stopping, StateNow(orchestrator));
    }

    [Fact]
    public void Hello_of_the_new_document_gives_nothing_while_stopping()
    {
        var (orchestrator, _) = Closing();

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.Empty(ready.Commands);
        Assert.Null(ready.Snapshot);
    }

    // ── Termin ────────────────────────────────────────────────────────────────

    /// <summary>Termin na zegarze testu przez prawdziwy scheduler: nic przed 3 s, a potem <c>StopApp</c> bez anulowania samego siebie.</summary>
    [Fact]
    public void Deadline_on_the_clock_gives_nothing_before_three_seconds_and_then_releases_the_stop()
    {
        var time = new FakeTimeProvider(T0);
        var posted = new List<IOrchestratorMessage>();
        using var timers = new TimerScheduler(time, posted.Add);
        var (orchestrator, decision) = Closing(time: time);
        var prepare = PrepareOf(decision);
        timers.Execute(DeadlineOf(decision));

        time.Advance(TimeSpan.FromMilliseconds(2999));
        Assert.Empty(posted);
        Assert.Equal(AppLifecycleState.Stopping, StateNow(orchestrator));

        time.Advance(TimeSpan.FromMilliseconds(1));
        var released = orchestrator.Handle(Assert.IsType<TimerElapsed>(Assert.Single(posted)));

        Assert.Equal("netflix", Assert.IsType<StopApp>(Assert.Single(released.Commands)).AppId);
        Assert.Null(released.Snapshot);
        AssertResolved(released, prepare.CmdId, CloseOutcome.Timeout);
    }

    [Fact]
    public void Foreign_timer_before_the_deadline_gives_nothing_and_the_wait_goes_on()
    {
        var (orchestrator, decision) = Closing();

        var foreign = orchestrator.Handle(new TimerElapsed(9999));

        Assert.Empty(foreign.Commands);
        Assert.Null(foreign.Snapshot);
        Assert.Null(foreign.CloseResolved);
        AssertReleased(orchestrator.Handle(new PageCloseReady("netflix", PrepareOf(decision).CmdId)), decision);
    }

    [Fact]
    public void Late_answer_after_the_deadline_is_a_stale_answer_with_no_second_stop()
    {
        var (orchestrator, decision) = Closing();
        var prepare = PrepareOf(decision);
        orchestrator.Handle(new TimerElapsed(DeadlineOf(decision).TimerId));

        AssertStale(orchestrator.Handle(new PageCloseReady("netflix", prepare.CmdId)), prepare.CmdId);
        AssertStale(orchestrator.Handle(new PagePrepareCloseDropped("netflix", prepare.CmdId, "sendFailed")), prepare.CmdId, "sendFailed");
    }

    [Fact]
    public void Late_deadline_after_the_answer_gives_nothing()
    {
        var (orchestrator, decision) = Closing();
        orchestrator.Handle(new PageCloseReady("netflix", PrepareOf(decision).CmdId));

        var late = orchestrator.Handle(new TimerElapsed(DeadlineOf(decision).TimerId));

        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
        Assert.Null(late.CloseResolved);
    }

    // ── Stare odpowiedzi ──────────────────────────────────────────────────────

    [Fact]
    public void Another_cmd_id_in_the_wait_is_a_stale_answer_and_the_wait_goes_on()
    {
        var (orchestrator, decision) = Closing();
        var prepare = PrepareOf(decision);

        AssertStale(orchestrator.Handle(new PageCloseReady("netflix", prepare.CmdId + 1000)), prepare.CmdId + 1000);

        AssertReleased(orchestrator.Handle(new PageCloseReady("netflix", prepare.CmdId)), decision);
    }

    [Theory]
    [InlineData("netflix")]
    [InlineData("nope")]
    public void Answer_with_nothing_waiting_is_a_stale_answer(string appId)
    {
        var (orchestrator, _) = Started();

        var result = orchestrator.Handle(new PageCloseReady(appId, 7));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        Assert.Equal(new CloseResolved(appId, 7, CloseOutcome.StaleAnswer, null, AppFailed: false), result.CloseResolved);
    }

    // ── Zniknięcie procesu ────────────────────────────────────────────────────

    [Fact]
    public void Process_exit_in_the_wait_finishes_the_stop_cancels_the_deadline_and_sends_no_stop()
    {
        var (orchestrator, decision) = Closing();
        var prepare = PrepareOf(decision);

        var exited = orchestrator.Handle(new ProcessExited("netflix"));

        Assert.Equal(AppLifecycleState.NotRunning, StateOf(exited.Snapshot!, "netflix"));
        Assert.DoesNotContain(exited.Commands, command => command is StopApp);
        Assert.Contains(exited.Commands, command => command is CancelTimer cancel && cancel.TimerId == DeadlineOf(decision).TimerId);
        Assert.Contains(exited.Commands, command => command is CancelTimer cancel && cancel.TimerId == StopTimeoutOf(decision).TimerId);
        Assert.Contains(exited.Commands, command => command is ForgetProcessTree { RootPid: 4321 });
        Assert.Null(exited.CloseResolved);

        AssertStale(orchestrator.Handle(new PageCloseReady("netflix", prepare.CmdId)), prepare.CmdId);
        var late = orchestrator.Handle(new TimerElapsed(DeadlineOf(decision).TimerId));
        Assert.Empty(late.Commands);
        Assert.Null(late.CloseResolved);
    }

    [Fact]
    public void Process_exit_in_the_wait_of_a_restart_starts_the_app_once()
    {
        var (orchestrator, decision) = Closing(restart: true);

        var exited = orchestrator.Handle(new ProcessExited("netflix"));

        Assert.Single(exited.Commands.OfType<StartApp>());
        Assert.DoesNotContain(exited.Commands, command => command is StopApp);
        Assert.Contains(exited.Commands, command => command is CancelTimer cancel && cancel.TimerId == DeadlineOf(decision).TimerId);
        Assert.Equal(AppLifecycleState.Starting, StateOf(exited.Snapshot!, "netflix"));
    }

    // ── Timeout Stopping ──────────────────────────────────────────────────────

    /// <summary><c>stoppingTimeout</c> krótszy niż termin: <c>Failed</c> kasuje czekanie, bez stopu teraz i później.</summary>
    [Fact]
    public void Stopping_timeout_in_the_wait_fails_the_tile_cancels_the_deadline_and_sends_no_stop()
    {
        var config = TwoApps() with { Settings = new Settings { StoppingTimeout = 2 } };
        var (orchestrator, decision) = Closing(config: config);
        var prepare = PrepareOf(decision);
        Assert.Equal(T0.AddSeconds(2), StopTimeoutOf(decision).Due);

        var failed = orchestrator.Handle(new TimerElapsed(StopTimeoutOf(decision).TimerId));

        Assert.Equal(AppLifecycleState.Failed, StateOf(failed.Snapshot!, "netflix"));
        Assert.DoesNotContain(failed.Commands, command => command is StopApp);
        Assert.Contains(failed.Commands, command => command is CancelTimer cancel && cancel.TimerId == DeadlineOf(decision).TimerId);
        Assert.Contains(failed.Commands, command => command is MuteProcessTree { RootPid: 4321 });
        Assert.Null(failed.CloseResolved);

        var late = orchestrator.Handle(new TimerElapsed(DeadlineOf(decision).TimerId));
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
        AssertStale(orchestrator.Handle(new PageCloseReady("netflix", prepare.CmdId)), prepare.CmdId);
    }

    // ── Failed ────────────────────────────────────────────────────────────────

    [Fact]
    public void Close_from_failed_goes_the_same_way_and_no_session_releases_the_stop_at_once()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        orchestrator.Handle(new CdpLost("netflix"));

        var decision = orchestrator.Handle(new CloseApp("netflix"));
        var prepare = PrepareOf(decision);
        Assert.DoesNotContain(decision.Commands, command => command is StopApp);
        Assert.Equal(AppLifecycleState.Stopping, StateOf(decision.Snapshot!, "netflix"));

        var released = orchestrator.Handle(new PagePrepareCloseDropped("netflix", prepare.CmdId, "noSession"));

        AssertReleased(released, decision);
        AssertResolved(released, prepare.CmdId, CloseOutcome.Dropped, "noSession", appFailed: true);
    }

    /// <summary>
    /// S42 (the process died) and no <c>hello</c> after adoption (channel detached): the command from <c>Failed</c> carries
    /// <c>AppFailed</c>, and so does <see cref="CloseResolved"/>, so both entries go to <c>info</c>; the stop goes the usual way.
    /// </summary>
    [Theory]
    [InlineData("processExited", "noSession", false)]
    [InlineData("processExited", "noSession", true)]
    [InlineData("cdpLost", "noChannel", false)]
    [InlineData("cdpLost", "noChannel", true)]
    [InlineData("cdpLost", "version", true)]
    public void Close_or_restart_from_failed_marks_the_command_and_the_resolution_app_failed(string fact, string reason, bool restart)
    {
        var orchestrator = FailedBy(fact);

        var decision = orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix"));
        var prepare = PrepareOf(decision);
        Assert.True(prepare.AppFailed);

        var released = orchestrator.Handle(new PagePrepareCloseDropped("netflix", prepare.CmdId, reason));

        AssertReleased(released, decision);
        AssertResolved(released, prepare.CmdId, CloseOutcome.Dropped, reason, appFailed: true);
        var stopped = orchestrator.Handle(new CommandCompleted(released.Commands[0].CmdId));
        Assert.Equal(restart ? AppLifecycleState.Starting : AppLifecycleState.NotRunning, StateOf(stopped.Snapshot!, "netflix"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Close_or_restart_from_background_is_not_app_failed(bool restart)
    {
        var (orchestrator, decision) = Closing(restart);
        var prepare = PrepareOf(decision);
        Assert.False(prepare.AppFailed);

        var released = orchestrator.Handle(new PagePrepareCloseDropped("netflix", prepare.CmdId, "noSession"));

        AssertResolved(released, prepare.CmdId, CloseOutcome.Dropped, "noSession", appFailed: false);
    }

    [Fact]
    public void Deadline_of_a_close_from_failed_is_a_timeout_that_keeps_app_failed()
    {
        var orchestrator = FailedBy("cdpLost");
        var decision = orchestrator.Handle(new CloseApp("netflix"));
        var prepare = PrepareOf(decision);

        var released = orchestrator.Handle(new TimerElapsed(DeadlineOf(decision).TimerId));

        Assert.Equal("netflix", Assert.IsType<StopApp>(Assert.Single(released.Commands)).AppId);
        AssertResolved(released, prepare.CmdId, CloseOutcome.Timeout, appFailed: true);
    }

    [Fact]
    public void Stale_answer_after_a_close_from_failed_is_not_app_failed()
    {
        var orchestrator = FailedBy("cdpLost");
        var decision = orchestrator.Handle(new CloseApp("netflix"));
        var prepare = PrepareOf(decision);
        orchestrator.Handle(new PageCloseReady("netflix", prepare.CmdId));

        AssertStale(orchestrator.Handle(new PagePrepareCloseDropped("netflix", prepare.CmdId, "noSession")), prepare.CmdId, "noSession");
    }

    [Fact]
    public void A_second_close_after_a_stopping_timeout_waits_on_its_own_cmd_id_and_the_old_one_is_stale()
    {
        var (orchestrator, first) = Closing();
        orchestrator.Handle(new TimerElapsed(StopTimeoutOf(first).TimerId));

        var second = orchestrator.Handle(new CloseApp("netflix"));

        AssertStale(orchestrator.Handle(new PageCloseReady("netflix", PrepareOf(first).CmdId)), PrepareOf(first).CmdId);
        var oldDeadline = orchestrator.Handle(new TimerElapsed(DeadlineOf(first).TimerId));
        Assert.Empty(oldDeadline.Commands);
        AssertReleased(orchestrator.Handle(new PageCloseReady("netflix", PrepareOf(second).CmdId)), second);
    }

    // ── Bez blokady ───────────────────────────────────────────────────────────

    [Fact]
    public void The_wait_blocks_neither_home_nor_another_app_and_a_restart_ends_as_a_close_then()
    {
        var (orchestrator, decision) = Closing(restart: true);

        var plex = orchestrator.Handle(new LaunchApp("plex"));
        Assert.Single(plex.Commands.OfType<StartApp>());
        orchestrator.Handle(new AppWindowAttached("plex", 0x55, 55, Adopted: false));

        var released = orchestrator.Handle(new PageCloseReady("netflix", PrepareOf(decision).CmdId));
        var stopped = orchestrator.Handle(new CommandCompleted(released.Commands[0].CmdId));

        Assert.DoesNotContain(stopped.Commands, command => command is StartApp);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(stopped.Snapshot!, "netflix"));
        Assert.Equal(AppLifecycleState.Foreground, StateOf(stopped.Snapshot!, "plex"));
    }
}
