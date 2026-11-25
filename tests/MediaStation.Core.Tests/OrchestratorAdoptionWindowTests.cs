using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 11.5 (AD-14, "Okno adopcji"; DW-190, DW-191, DW-192): the flag <c>AdoptionPending</c> comes from <see cref="AppWindowAttached.Adopted"/> in
/// <c>NotRunning</c> and in <c>Starting</c>, has one fixed deadline <c>cdpConnectTimeout + 3 × cdpReconnectTimeout</c> that every lowering cancels, and
/// the Back, pause and close deadlines of a command sent in the window end with <c>reason: adoptionPending</c>.
/// </summary>
public class OrchestratorAdoptionWindowTests
{
    private const string Window = "adoptionWindow";

    private static Action Act(ActionKind kind) => new(kind, ActionPhase.Press, ActionSource.Remote, 1);

    private static AppWindowAttached Attach(string appId = "netflix", bool adopted = true) => new(appId, 0x1A2B, 4321, adopted);

    private static ShellSnapshot SnapshotOf(OrchestratorResult result) => Assert.IsType<ShellSnapshot>(result.Snapshot);

    private static ScheduleTimer TimerOf(OrchestratorResult result, string owner) =>
        Assert.Single(result.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == owner);

    private static CoreOrchestrator WithSettings(Settings settings, FakeTimeProvider time)
    {
        var config = new LoadedConfig(
            new AppsConfig([
                new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
                new NativeApp("plex", AppCategory.Game, "Plex", "plex.png", "C:\\Plex\\Plex.exe"),
            ]),
            new InputConfig([], []),
            settings);
        var orchestrator = new CoreOrchestrator(config, time);
        orchestrator.Handle(new OrchestratorStarted());
        return orchestrator;
    }

    // ── The deadline of the window ────────────────────────────────────────────

    [Fact]
    public void Adoption_of_a_web_app_raises_the_flag_and_schedules_one_deadline_from_the_default_settings()
    {
        var (orchestrator, _) = Started();

        var adopted = orchestrator.Handle(Attach());

        var window = TimerOf(adopted, Window);
        Assert.Equal(T0 + TimeSpan.FromSeconds(15 + (3 * 30)), window.Due);
        Assert.Equal(Window, window.Owner);
        Assert.Equal(AppLifecycleState.Background, StateOf(SnapshotOf(adopted), "netflix"));
    }

    [Fact]
    public void The_deadline_comes_from_the_settings_of_the_run()
    {
        var time = new FakeTimeProvider(T0);
        var orchestrator = WithSettings(new Settings { CdpConnectTimeout = 10, CdpReconnectTimeout = 20 }, time);

        var adopted = orchestrator.Handle(Attach());

        Assert.Equal(T0 + TimeSpan.FromSeconds(10 + (3 * 20)), TimerOf(adopted, Window).Due);
    }

    [Theory]
    [InlineData("plex", true)]
    [InlineData("netflix", false)]
    public void An_app_without_a_page_or_a_process_this_instance_started_gets_no_window(string appId, bool adopted)
    {
        var (orchestrator, _) = Started();

        var attached = orchestrator.Handle(Attach(appId, adopted));

        Assert.DoesNotContain(attached.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Window);
        var key = orchestrator.Handle(new LaunchApp(appId));
        Assert.DoesNotContain(key.Commands, command => command is SendPageAction { AdoptionPending: true });
    }

    [Fact]
    public void A_start_by_this_instance_raises_no_flag_and_no_deadline()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));

        var attached = orchestrator.Handle(Attach(adopted: false));

        Assert.Equal(AppLifecycleState.Foreground, StateOf(SnapshotOf(attached), "netflix"));
        Assert.DoesNotContain(attached.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Window);
        Assert.False(Assert.IsType<SendPageAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands)).AdoptionPending);
    }

    [Fact]
    public void The_deadline_with_the_flag_up_lowers_it_and_leaves_a_trace_without_commands_or_snapshot()
    {
        var (orchestrator, _) = Started();
        var window = TimerOf(orchestrator.Handle(Attach()), Window);
        orchestrator.Handle(new LaunchApp("netflix"));
        Assert.True(Assert.IsType<SendPageAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands)).AdoptionPending);

        var elapsed = orchestrator.Handle(new TimerElapsed(window.TimerId));

        Assert.Equal(new AdoptionWindowExpired("netflix"), elapsed.AdoptionWindowExpired);
        Assert.Empty(elapsed.Commands);
        Assert.Null(elapsed.Snapshot);
        Assert.False(Assert.IsType<SendPageAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands)).AdoptionPending);

        // A second elapse of the same id is nothing.
        var again = orchestrator.Handle(new TimerElapsed(window.TimerId));
        Assert.Null(again.AdoptionWindowExpired);
        Assert.Empty(again.Commands);
    }

    [Fact]
    public void The_commands_of_the_window_do_not_move_its_deadline()
    {
        var (orchestrator, _) = Started();
        var adopted = orchestrator.Handle(Attach());
        var window = TimerOf(adopted, Window);

        var results = new List<OrchestratorResult>
        {
            orchestrator.Handle(new LaunchApp("netflix")),
            orchestrator.Handle(Act(ActionKind.Ok)),
            orchestrator.Handle(Act(ActionKind.Back)),
            orchestrator.Handle(Act(ActionKind.Home)),
            orchestrator.Handle(new LaunchApp("netflix")),
        };

        Assert.All(results, result => Assert.DoesNotContain(result.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == Window));
        Assert.All(results, result => Assert.DoesNotContain(result.Commands.OfType<CancelTimer>(), cancel => cancel.TimerId == window.TimerId));
    }

    [Fact]
    public void A_second_fact_of_the_same_app_schedules_no_second_deadline()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(Attach());

        var second = orchestrator.Handle(Attach());

        Assert.DoesNotContain(second.Commands, command => command is ScheduleTimer);
    }

    // ── Every lowering cancels the deadline ───────────────────────────────────

    [Fact]
    public void The_ready_session_lowers_the_flag_and_cancels_the_deadline_so_a_late_elapse_is_nothing()
    {
        var (orchestrator, _) = Started();
        var window = TimerOf(orchestrator.Handle(Attach()), Window);

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.Contains(ready.Commands, command => command is CancelTimer cancel && cancel.TimerId == window.TimerId);
        Assert.Contains(ready.Commands, command => command is SendPagePause);
        var late = orchestrator.Handle(new TimerElapsed(window.TimerId));
        Assert.Null(late.AdoptionWindowExpired);
        Assert.Empty(late.Commands);
    }

    [Fact]
    public void The_ready_session_of_an_app_without_a_deadline_cancels_nothing()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));
        orchestrator.Handle(Attach(adopted: false));

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.DoesNotContain(ready.Commands, command => command is CancelTimer);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_stop_decision_lowers_the_flag_and_cancels_the_deadline(bool restart)
    {
        var (orchestrator, _) = Started();
        var window = TimerOf(orchestrator.Handle(Attach()), Window);

        var stop = orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix"));

        Assert.Contains(stop.Commands, command => command is CancelTimer cancel && cancel.TimerId == window.TimerId);
        Assert.True(Assert.Single(stop.Commands.OfType<SendPagePrepareClose>()).AdoptionPending);
        Assert.Null(orchestrator.Handle(new TimerElapsed(window.TimerId)).AdoptionWindowExpired);
    }

    public static TheoryData<string> FailureCauses => new() { "cdpLost", "processExited", "pageVersionRejected" };

    [Theory]
    [MemberData(nameof(FailureCauses))]
    public void Every_cause_of_the_failed_state_cancels_the_deadline(string cause)
    {
        var (orchestrator, _) = Started();
        var window = TimerOf(orchestrator.Handle(Attach()), Window);
        IOrchestratorMessage message = cause switch
        {
            "cdpLost" => new CdpLost("netflix"),
            "processExited" => new ProcessExited("netflix"),
            _ => new PageVersionRejected("netflix", 2),
        };

        var failed = orchestrator.Handle(message);

        Assert.Equal(AppLifecycleState.Failed, StateOf(SnapshotOf(failed), "netflix"));
        Assert.Contains(failed.Commands, command => command is CancelTimer cancel && cancel.TimerId == window.TimerId);
        Assert.Null(orchestrator.Handle(new TimerElapsed(window.TimerId)).AdoptionWindowExpired);
    }

    [Fact]
    public void The_failed_start_command_after_an_adoption_cancels_the_deadline_of_an_adoption_that_followed()
    {
        var (orchestrator, _) = Started();
        var start = Assert.Single(orchestrator.Handle(new LaunchApp("netflix")).Commands.OfType<StartApp>());
        var attached = orchestrator.Handle(Attach());
        var window = TimerOf(attached, Window);

        var failed = orchestrator.Handle(new CommandFailed(start.CmdId, ErrorCode.Unexpected));

        Assert.Equal(AppLifecycleState.Failed, StateOf(SnapshotOf(failed), "netflix"));
        Assert.Contains(failed.Commands, command => command is CancelTimer cancel && cancel.TimerId == window.TimerId);
    }

    // ── OK during the probe (DW-191) ──────────────────────────────────────────

    [Fact]
    public void Ok_during_the_probe_takes_the_adopted_session_to_the_foreground_with_the_window()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));

        var attached = orchestrator.Handle(Attach());

        Assert.Equal(AppLifecycleState.Foreground, StateOf(SnapshotOf(attached), "netflix"));
        Assert.Contains(attached.Commands, command => command is ActivateWindow);
        Assert.Equal(T0 + TimeSpan.FromSeconds(105), TimerOf(attached, Window).Due);
        Assert.True(Assert.IsType<SendPageAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Down)).Commands)).AdoptionPending);
        var back = orchestrator.Handle(Act(ActionKind.Back));
        Assert.True(Assert.Single(back.Commands.OfType<SendPageBack>()).AdoptionPending);
        var home = orchestrator.Handle(Act(ActionKind.Home));
        Assert.True(Assert.Single(home.Commands.OfType<SendPagePause>()).AdoptionPending);
        ConfirmPause(orchestrator, home);
        Assert.True(Assert.Single(orchestrator.Handle(new CloseApp("netflix")).Commands.OfType<SendPagePrepareClose>()).AdoptionPending);
    }

    [Fact]
    public void Ok_during_the_probe_after_home_compensates_and_still_raises_the_window()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));
        orchestrator.Handle(Act(ActionKind.Home));

        var attached = orchestrator.Handle(Attach());

        Assert.Equal(AppLifecycleState.Background, StateOf(SnapshotOf(attached), "netflix"));
        Assert.DoesNotContain(attached.Commands, command => command is ActivateWindow);
        Assert.Contains(attached.Commands, command => command is MinimizeWindow);
        Assert.Equal(T0 + TimeSpan.FromSeconds(105), TimerOf(attached, Window).Due);
        Assert.True(Assert.Single(orchestrator.Handle(new CloseApp("netflix")).Commands.OfType<SendPagePrepareClose>()).AdoptionPending);
    }

    // ── Deadlines of the commands sent in the window (DW-192) ─────────────────

    [Fact]
    public void Back_in_the_window_that_gets_no_answer_ends_with_the_adoption_reason_and_leaves_for_home()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));
        orchestrator.Handle(Attach());
        var back = orchestrator.Handle(Act(ActionKind.Back));
        var timer = TimerOf(back, "back");

        var elapsed = orchestrator.Handle(new TimerElapsed(timer.TimerId));

        var resolved = Assert.IsType<BackResolved>(elapsed.BackResolved);
        Assert.Equal(BackOutcome.Timeout, resolved.Outcome);
        Assert.Equal(PageDropReasons.AdoptionPending, resolved.Reason);
        Assert.Equal(AppLifecycleState.Background, StateOf(SnapshotOf(elapsed), "netflix"));
        Assert.Single(elapsed.Commands.OfType<SendPagePause>());
    }

    [Fact]
    public void Back_after_the_ready_session_that_gets_no_answer_keeps_the_warning_without_a_reason()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));
        orchestrator.Handle(Attach());
        orchestrator.Handle(new PageSessionReady("netflix"));
        var back = orchestrator.Handle(Act(ActionKind.Back));
        Assert.False(Assert.Single(back.Commands.OfType<SendPageBack>()).AdoptionPending);

        var elapsed = orchestrator.Handle(new TimerElapsed(TimerOf(back, "back").TimerId));

        Assert.Equal(BackOutcome.Timeout, elapsed.BackResolved!.Outcome);
        Assert.Null(elapsed.BackResolved.Reason);
    }

    [Fact]
    public void A_pause_sent_in_the_window_that_runs_out_ends_with_the_adoption_reason_and_one_that_the_ready_session_took_over_does_not()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));
        orchestrator.Handle(Attach());
        var home = orchestrator.Handle(Act(ActionKind.Home));
        var pause = Assert.Single(home.Commands.OfType<SendPagePause>());
        Assert.True(pause.AdoptionPending);

        var timeout = orchestrator.Handle(new TimerElapsed(TimerOf(home, "pause").TimerId));

        Assert.Equal(new PauseResolved("netflix", pause.CmdId, PauseOutcome.Timeout, PageDropReasons.AdoptionPending), timeout.PauseResolved);

        // The same wait, but the ready session sends a new pause that the deadline then belongs to.
        var (second, _) = Started();
        second.Handle(new LaunchApp("netflix"));
        second.Handle(Attach());
        var secondHome = second.Handle(Act(ActionKind.Home));
        var ready = second.Handle(new PageSessionReady("netflix"));
        var taken = Assert.Single(ready.Commands.OfType<SendPagePause>());
        Assert.False(taken.AdoptionPending);

        var takenTimeout = second.Handle(new TimerElapsed(TimerOf(secondHome, "pause").TimerId));

        Assert.Equal(new PauseResolved("netflix", taken.CmdId, PauseOutcome.Timeout, null), takenTimeout.PauseResolved);
    }

    [Fact]
    public void A_pause_deadline_before_the_ready_session_is_still_session_pending_without_a_reason()
    {
        var (orchestrator, _) = Started();
        var adopted = orchestrator.Handle(Attach());

        var elapsed = orchestrator.Handle(new TimerElapsed(TimerOf(adopted, "pause").TimerId));

        Assert.Equal(new PauseResolved("netflix", null, PauseOutcome.SessionPending, null), elapsed.PauseResolved);
    }

    [Fact]
    public void A_close_sent_in_the_window_that_runs_out_ends_with_the_adoption_reason_and_a_close_after_the_ready_session_does_not()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(Attach());
        var close = orchestrator.Handle(new CloseApp("netflix"));
        var prepare = Assert.Single(close.Commands.OfType<SendPagePrepareClose>());

        var elapsed = orchestrator.Handle(new TimerElapsed(TimerOf(close, "close").TimerId));

        Assert.Equal(new CloseResolved("netflix", prepare.CmdId, CloseOutcome.Timeout, PageDropReasons.AdoptionPending, AppFailed: false), elapsed.CloseResolved);
        Assert.Single(elapsed.Commands.OfType<StopApp>());

        var (second, _) = Started();
        second.Handle(Attach());
        second.Handle(new PageSessionReady("netflix"));
        var secondClose = second.Handle(new CloseApp("netflix"));
        var secondPrepare = Assert.Single(secondClose.Commands.OfType<SendPagePrepareClose>());
        Assert.False(secondPrepare.AdoptionPending);

        var secondElapsed = second.Handle(new TimerElapsed(TimerOf(secondClose, "close").TimerId));

        Assert.Equal(new CloseResolved("netflix", secondPrepare.CmdId, CloseOutcome.Timeout, null, AppFailed: false), secondElapsed.CloseResolved);
    }
}
