using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Opuszczenie aplikacji <c>web</c> (AD-5, AD-14): od razu <c>pause</c>, termin, shell i routing, a <c>mute</c> i <c>minimize</c> po wyniku albo terminie.
/// Wiersze macierzy planu wpisu 17: ścieżki Orchestratora. Ocena foreground w czekaniu jest w <see cref="OrchestratorForegroundTests"/>, a kontrakt hosta w <c>BrowserHostTests.Pause</c>.
/// </summary>
public class OrchestratorLeaveTests
{
    private const long NetflixHwnd = 0x1A2B;
    private const int NetflixPid = 4321;

    private static Action Home(ActionPhase phase = ActionPhase.Press) => new(ActionKind.Home, phase, ActionSource.Remote, 2);

    private static SendPagePause PauseOf(OrchestratorResult result) => Assert.Single(result.Commands.OfType<SendPagePause>());

    private static ScheduleTimer DeadlineOf(OrchestratorResult result) => Assert.Single(result.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == "pause");

    private static (CoreOrchestrator Orchestrator, OrchestratorResult Home) LeftNetflix(TimeProvider? time = null)
    {
        var (orchestrator, _) = Started(time);
        Foreground(orchestrator, "netflix");
        return (orchestrator, orchestrator.Handle(Home()));
    }

    private static void AssertTail(IEnumerable<Command> commands)
    {
        var list = commands.ToList();
        Assert.Equal(NetflixPid, Assert.IsType<MuteProcessTree>(list[0]).RootPid);
        Assert.Equal(NetflixHwnd, Assert.IsType<MinimizeWindow>(list[1]).Hwnd);
    }

    private static void AssertNoEffect(OrchestratorResult result)
    {
        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    private static void AssertResolved(OrchestratorResult result, long? cmdId, PauseOutcome outcome, string? reason = null) =>
        Assert.Equal(new PauseResolved("netflix", cmdId, outcome, reason), result.PauseResolved);

    // ── Home ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Home_sends_pause_deadline_shell_and_routing_at_once_with_a_background_snapshot_and_without_hiding()
    {
        var (_, home) = LeftNetflix();

        Assert.Collection(
            home.Commands,
            command => Assert.Equal("netflix", Assert.IsType<SendPagePause>(command).AppId),
            command => Assert.Equal(new ScheduleTimer(command.CmdId, ((ScheduleTimer)command).TimerId, "pause", T0.AddMilliseconds(500)), command),
            command => Assert.IsType<ShowShell>(command),
            command => Assert.Equal(InputMode.Shell, Assert.IsType<SetInputRouting>(command).Mode));
        Assert.Equal(AppLifecycleState.Background, StateOf(home.Snapshot!, "netflix"));
    }

    [Fact]
    public void Paused_answer_cancels_the_deadline_then_mutes_and_minimizes_without_a_snapshot()
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);

        var rest = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 42.5));

        Assert.Equal(DeadlineOf(home).TimerId, Assert.IsType<CancelTimer>(rest.Commands[0]).TimerId);
        AssertTail(rest.Commands.Skip(1));
        Assert.Equal(3, rest.Commands.Count);
        Assert.Null(rest.Snapshot);
        AssertResolved(rest, pause.CmdId, PauseOutcome.Paused);
    }

    [Fact]
    public void Deadline_uses_the_configured_pause_confirm_ms()
    {
        var config = TwoApps() with { Settings = new Settings { PauseConfirmMs = 1234 } };
        var (orchestrator, _) = StartedWith(config);
        Foreground(orchestrator, "netflix");

        var home = orchestrator.Handle(Home());

        Assert.Equal(T0.AddMilliseconds(1234), DeadlineOf(home).Due);
    }

    [Theory]
    [InlineData("moonlight-pc")]
    public void Moonlight_keeps_the_old_order_without_pause_or_deadline_on_every_path(string appId)
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        Foreground(orchestrator, appId);

        var home = orchestrator.Handle(Home());
        Assert.Equal([typeof(MuteProcessTree), typeof(MinimizeWindow), typeof(ShowShell), typeof(SetInputRouting)], home.Commands.Select(command => command.GetType()));

        var back = orchestrator.Handle(new LaunchApp(appId));
        var wake = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        Assert.Equal([typeof(MuteProcessTree), typeof(MinimizeWindow), typeof(ShowShell), typeof(SetInputRouting)], wake.Commands.Select(command => command.GetType()));

        Assert.DoesNotContain(home.Commands.Concat(back.Commands).Concat(wake.Commands), command => command is SendPagePause);
    }

    [Fact]
    public void Native_keeps_the_old_order_without_pause_or_deadline()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "plex");

        var home = orchestrator.Handle(Home());

        Assert.Equal([typeof(MuteProcessTree), typeof(MinimizeWindow), typeof(ShowShell), typeof(SetInputRouting)], home.Commands.Select(command => command.GetType()));
        Assert.Null(orchestrator.Handle(new AppWindowAttached("plex", 1, 2, Adopted: false)).PauseResolved);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Back_exit_runs_the_same_leave_and_the_answer_or_deadline_gives_the_rest(bool deadline)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        var back = orchestrator.Handle(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 2));
        var send = Assert.IsType<SendPageBack>(back.Commands[0]);
        var backTimer = Assert.IsType<ScheduleTimer>(back.Commands[1]);

        var exit = orchestrator.Handle(deadline ? new TimerElapsed(backTimer.TimerId) : new PageBackAnswered("netflix", send.CmdId, false));

        Assert.Equal(!deadline, exit.Commands.OfType<CancelTimer>().Any(cancel => cancel.TimerId == backTimer.TimerId));
        Assert.DoesNotContain(exit.Commands, command => command is MuteProcessTree or MinimizeWindow);
        Assert.Equal(ActionKind.Home, Assert.Single(exit.Actions).Kind);

        var rest = orchestrator.Handle(new PagePauseAnswered("netflix", PauseOf(exit).CmdId, true, 1));

        Assert.Equal(DeadlineOf(exit).TimerId, Assert.IsType<CancelTimer>(rest.Commands[0]).TimerId);
        AssertTail(rest.Commands.Skip(1));
    }

    // ── Wynik ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Not_paused_answer_is_the_next_step_with_its_outcome()
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);

        var rest = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, false, 7));

        AssertTail(rest.Commands.Skip(1));
        AssertResolved(rest, pause.CmdId, PauseOutcome.NotPaused);
    }

    [Theory]
    [InlineData("noChannel")]
    [InlineData("noSession")]
    [InlineData("sendFailed")]
    [InlineData("noRuntime")]
    [InlineData("error")]
    [InlineData("unhandled")]
    public void Dropped_pause_is_the_next_step_at_once_with_the_reason(string reason)
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);

        var rest = orchestrator.Handle(new PagePauseDropped("netflix", pause.CmdId, reason));

        Assert.Equal(DeadlineOf(home).TimerId, Assert.IsType<CancelTimer>(rest.Commands[0]).TimerId);
        AssertTail(rest.Commands.Skip(1));
        AssertResolved(rest, pause.CmdId, PauseOutcome.Dropped, reason);
    }

    [Fact]
    public void Hung_page_is_the_next_step_at_the_deadline_without_cancelling_it()
    {
        var (orchestrator, home) = LeftNetflix();

        var rest = orchestrator.Handle(new TimerElapsed(DeadlineOf(home).TimerId));

        Assert.Equal(2, rest.Commands.Count);
        AssertTail(rest.Commands);
        AssertResolved(rest, PauseOf(home).CmdId, PauseOutcome.Timeout);
    }

    [Fact]
    public void Answer_after_the_deadline_is_stale_and_gives_no_commands()
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);
        orchestrator.Handle(new TimerElapsed(DeadlineOf(home).TimerId));

        var late = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 1));

        AssertNoEffect(late);
        AssertResolved(late, pause.CmdId, PauseOutcome.StaleAnswer);
    }

    [Fact]
    public void Second_answer_and_a_late_deadline_after_the_end_change_nothing()
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);
        orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 1));

        var second = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, false, 1));
        AssertNoEffect(second);
        AssertResolved(second, pause.CmdId, PauseOutcome.StaleAnswer);

        var timer = orchestrator.Handle(new TimerElapsed(DeadlineOf(home).TimerId));
        AssertNoEffect(timer);
        Assert.Null(timer.PauseResolved);
    }

    [Fact]
    public void Answer_with_another_cmd_id_or_app_leaves_the_wait_alive()
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);

        var other = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId + 100, true, 1));
        AssertNoEffect(other);
        AssertResolved(other, pause.CmdId + 100, PauseOutcome.StaleAnswer);

        AssertNoEffect(orchestrator.Handle(new PagePauseAnswered("plex", pause.CmdId, true, 1)));

        AssertTail(orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 1)).Commands.Skip(1));
    }

    [Fact]
    public void Drop_after_the_end_is_stale_with_its_reason_and_gives_no_commands()
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);
        orchestrator.Handle(new TimerElapsed(DeadlineOf(home).TimerId));

        var late = orchestrator.Handle(new PagePauseDropped("netflix", pause.CmdId, "sendFailed"));

        AssertNoEffect(late);
        AssertResolved(late, pause.CmdId, PauseOutcome.StaleAnswer, "sendFailed");
    }

    // ── Nowa decyzja w czekaniu ───────────────────────────────────────────────

    public static TheoryData<string, IOrchestratorMessage> NewDecisions() => new()
    {
        { "home", Home() },
        { "launch", new LaunchApp("netflix") },
        { "close", new CloseApp("netflix") },
        { "restart", new RestartApp("netflix") },
        { "wybudzenie", new SystemResumed("PBT_APMRESUMEAUTOMATIC") },
        { "cdp", new CdpLost("netflix") },
        { "wersja strony", new PageVersionRejected("netflix", 2) },
        { "openMoonlight", new OpenMoonlight() },
    };

    [Theory]
    [MemberData(nameof(NewDecisions))]
    public void New_decision_first_ends_the_leave_then_issues_its_own_commands_and_a_late_answer_is_stale(string name, IOrchestratorMessage message)
    {
        Assert.NotEmpty(name);
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);

        var decided = orchestrator.Handle(message);

        Assert.Equal(DeadlineOf(home).TimerId, Assert.IsType<CancelTimer>(decided.Commands[0]).TimerId);
        AssertTail(decided.Commands.Skip(1));
        Assert.Single(decided.Commands.OfType<MuteProcessTree>());
        Assert.DoesNotContain(decided.Commands, command => command is SendPagePause);
        Assert.Null(decided.PauseResolved);

        var late = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 1));
        Assert.Empty(late.Commands);
        AssertResolved(late, pause.CmdId, PauseOutcome.StaleAnswer);
    }

    /// <summary>Ticket 14.13: a wake over a waiting leave ends the leave first, then shows the shell once and renews the session.</summary>
    [Fact]
    public void Wake_over_a_waiting_leave_ends_it_then_shows_the_shell_once_and_renews()
    {
        var (orchestrator, home) = LeftNetflix();

        var decided = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Equal(DeadlineOf(home).TimerId, Assert.IsType<CancelTimer>(decided.Commands[0]).TimerId);
        Assert.Single(decided.Commands.OfType<ShowShell>());
        Assert.IsType<ShowShell>(decided.Commands[^2]);
        Assert.IsType<RenewSession>(decided.Commands[^1]);
        Assert.DoesNotContain(decided.Commands, command => command is SetInputRouting);
    }

    [Fact]
    public void Return_of_the_same_app_ends_with_the_window_on_top_and_sound()
    {
        var (orchestrator, _) = LeftNetflix();

        var back = orchestrator.Handle(new LaunchApp("netflix"));

        Assert.Equal(
            [typeof(CancelTimer), typeof(MuteProcessTree), typeof(MinimizeWindow), typeof(ActivateWindow), typeof(UnmuteProcessTree), typeof(SetInputRouting)],
            back.Commands.Select(command => command.GetType()));
        Assert.Equal(AppLifecycleState.Foreground, StateOf(back.Snapshot!, "netflix"));
    }

    [Fact]
    public void Launch_of_another_app_ends_the_leave_and_starts_it_in_the_same_step_without_a_second_pause()
    {
        var (orchestrator, _) = LeftNetflix();

        var launch = orchestrator.Handle(new LaunchApp("plex"));

        Assert.Equal(
            [typeof(CancelTimer), typeof(MuteProcessTree), typeof(MinimizeWindow), typeof(StartApp), typeof(ScheduleTimer)],
            launch.Commands.Select(command => command.GetType()));
        Assert.Equal("plex", launch.Commands.OfType<StartApp>().Single().AppId);
    }

    [Fact]
    public void Launch_of_another_app_while_a_web_app_is_on_top_is_ignored_without_pause()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        var ignored = orchestrator.Handle(new LaunchApp("plex"));

        AssertNoEffect(ignored);
        Assert.Equal(new IgnoredIntent(nameof(LaunchApp), "plex", "inna aplikacja jest aktywna"), ignored.IgnoredIntent);
    }

    [Fact]
    public void Process_exit_drops_the_rest_cancels_the_deadline_and_enters_failed()
    {
        var (orchestrator, home) = LeftNetflix();

        var exited = orchestrator.Handle(new ProcessExited("netflix"));

        Assert.Equal(DeadlineOf(home).TimerId, Assert.IsType<CancelTimer>(exited.Commands[0]).TimerId);
        Assert.DoesNotContain(exited.Commands, command => command is MuteProcessTree or MinimizeWindow);
        Assert.Contains(exited.Commands, command => command is ForgetProcessTree);
        Assert.Equal(AppLifecycleState.Failed, StateOf(exited.Snapshot!, "netflix"));
    }

    [Theory]
    [InlineData("cdp")]
    [InlineData("wersja strony")]
    public void Failure_ends_the_leave_and_enters_failed_without_a_second_mute(string fact)
    {
        var (orchestrator, _) = LeftNetflix();

        var failed = orchestrator.Handle(fact == "cdp" ? new CdpLost("netflix") : new PageVersionRejected("netflix", 2));

        AssertTail(failed.Commands.Skip(1));
        Assert.Single(failed.Commands.OfType<MuteProcessTree>());
        Assert.Equal(AppLifecycleState.Failed, StateOf(failed.Snapshot!, "netflix"));
    }

    // ── Wybudzenie ────────────────────────────────────────────────────────────

    [Fact]
    public void Wake_in_foreground_gives_deadline_shell_routing_and_renew_at_once_and_pause_after_the_session_is_ready()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        var wake = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Equal(
            [typeof(ScheduleTimer), typeof(ShowShell), typeof(SetInputRouting), typeof(RenewSession)],
            wake.Commands.Select(command => command.GetType()));
        Assert.Equal(AppLifecycleState.Background, StateOf(wake.Snapshot!, "netflix"));

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));
        var pause = Assert.IsType<SendPagePause>(Assert.Single(ready.Commands));

        var rest = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 1));
        Assert.Equal(DeadlineOf(wake).TimerId, Assert.IsType<CancelTimer>(rest.Commands[0]).TimerId);
        AssertTail(rest.Commands.Skip(1));
        AssertResolved(rest, pause.CmdId, PauseOutcome.Paused);
    }

    [Fact]
    public void Deadline_before_the_session_is_ready_is_session_pending_and_a_late_ready_still_pauses()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        var wake = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        var rest = orchestrator.Handle(new TimerElapsed(DeadlineOf(wake).TimerId));

        AssertTail(rest.Commands);
        AssertResolved(rest, null, PauseOutcome.SessionPending);

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));
        var pause = Assert.IsType<SendPagePause>(Assert.Single(ready.Commands));

        var late = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 1));
        AssertNoEffect(late);
        AssertResolved(late, pause.CmdId, PauseOutcome.StaleAnswer);
    }

    [Fact]
    public void Wake_in_background_renews_and_the_ready_session_gets_pause_without_a_deadline()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");

        var wake = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        Assert.Collection(
            wake.Commands,
            command => Assert.IsType<ShowShell>(command),
            command => Assert.IsType<RenewSession>(command));

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));
        var pause = Assert.IsType<SendPagePause>(Assert.Single(ready.Commands));
        Assert.Null(ready.Snapshot);

        var answer = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, 1));
        AssertNoEffect(answer);
        AssertResolved(answer, pause.CmdId, PauseOutcome.StaleAnswer);
    }

    // ── Gotowość sesji ────────────────────────────────────────────────────────

    [Fact]
    public void Ready_session_in_foreground_gets_nothing()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        AssertNoEffect(orchestrator.Handle(new PageSessionReady("netflix")));
    }

    [Theory]
    [InlineData("notRunning")]
    [InlineData("starting")]
    [InlineData("failed")]
    [InlineData("stopping")]
    [InlineData("unknown")]
    public void Ready_session_outside_background_gets_nothing(string state)
    {
        var (orchestrator, _) = Started();
        switch (state)
        {
            case "starting":
                orchestrator.Handle(new LaunchApp("netflix"));
                break;
            case "failed":
                Foreground(orchestrator, "netflix");
                orchestrator.Handle(new CdpLost("netflix"));
                break;
            case "stopping":
                Background(orchestrator, "netflix");
                orchestrator.Handle(new CloseApp("netflix"));
                break;
        }

        AssertNoEffect(orchestrator.Handle(new PageSessionReady(state == "unknown" ? "nope" : "netflix")));
    }

    [Fact]
    public void Dropped_pause_after_home_is_closed_by_the_ready_session_after_the_outage()
    {
        var (orchestrator, home) = LeftNetflix();
        var pause = PauseOf(home);
        orchestrator.Handle(new PagePauseDropped("netflix", pause.CmdId, "noChannel"));

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.True(Assert.IsType<SendPagePause>(Assert.Single(ready.Commands)).CmdId > pause.CmdId);
    }

    [Fact]
    public void Ready_session_during_the_wait_takes_over_correlation_because_the_earlier_pause_may_have_reached_the_old_document()
    {
        var (orchestrator, home) = LeftNetflix();
        var first = PauseOf(home);

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));
        var second = Assert.IsType<SendPagePause>(Assert.Single(ready.Commands));

        var old = orchestrator.Handle(new PagePauseAnswered("netflix", first.CmdId, true, 1));
        AssertNoEffect(old);
        AssertResolved(old, first.CmdId, PauseOutcome.StaleAnswer);

        var rest = orchestrator.Handle(new PagePauseAnswered("netflix", second.CmdId, true, 1));
        AssertTail(rest.Commands.Skip(1));
        AssertResolved(rest, second.CmdId, PauseOutcome.Paused);
    }

    // ── Adopcja ───────────────────────────────────────────────────────────────

    [Fact]
    public void Adoption_cdp_lost_gives_the_rest_and_failed()
    {
        var (orchestrator, _) = Started();
        var adopted = orchestrator.Handle(new AppWindowAttached("netflix", NetflixHwnd, NetflixPid, Adopted: false));

        var failed = orchestrator.Handle(new CdpLost("netflix"));

        Assert.Equal(DeadlineOf(adopted).TimerId, Assert.IsType<CancelTimer>(failed.Commands[0]).TimerId);
        AssertTail(failed.Commands.Skip(1));
        Assert.Equal(AppLifecycleState.Failed, StateOf(failed.Snapshot!, "netflix"));
    }

    [Fact]
    public void Two_adoptions_wait_on_their_own_deadlines_and_a_failure_ends_only_its_own()
    {
        var (orchestrator, _) = StartedWith(TwoWebAndMoonlight());
        var first = orchestrator.Handle(new AppWindowAttached("netflix", NetflixHwnd, NetflixPid, Adopted: false));
        var second = orchestrator.Handle(new AppWindowAttached("plex-web", 0x2B3C, 24, Adopted: false));

        var failed = orchestrator.Handle(new CdpLost("netflix"));
        Assert.DoesNotContain(failed.Commands, command => command is CancelTimer cancel && cancel.TimerId == DeadlineOf(second).TimerId);
        Assert.Contains(failed.Commands, command => command is CancelTimer cancel && cancel.TimerId == DeadlineOf(first).TimerId);

        var rest = orchestrator.Handle(new TimerElapsed(DeadlineOf(second).TimerId));
        Assert.Equal(new MuteProcessTree(rest.Commands[0].CmdId, 24), rest.Commands[0]);
        Assert.Equal(new MinimizeWindow(rest.Commands[1].CmdId, 0x2B3C), rest.Commands[1]);
    }

    [Fact]
    public void Home_ends_every_waiting_adoption_in_apps_json_order()
    {
        var (orchestrator, _) = StartedWith(TwoWebAndMoonlight());
        orchestrator.Handle(new AppWindowAttached("plex-web", 0x2B3C, 24, Adopted: false));
        orchestrator.Handle(new AppWindowAttached("netflix", NetflixHwnd, NetflixPid, Adopted: false));

        var home = orchestrator.Handle(Home());

        Assert.Equal([NetflixPid, 24], home.Commands.OfType<MuteProcessTree>().Select(mute => mute.RootPid));
    }

    // ── Bez `pause` ───────────────────────────────────────────────────────────

    [Fact]
    public void Starting_late_window_compensation_and_failure_send_no_pause()
    {
        var (orchestrator, _) = Started();

        var launch = orchestrator.Handle(new LaunchApp("netflix"));
        var homeInStarting = orchestrator.Handle(Home());
        var compensated = orchestrator.Handle(new AppWindowAttached("netflix", NetflixHwnd, NetflixPid, Adopted: false));
        Assert.DoesNotContain(homeInStarting.Commands.Concat(compensated.Commands), command => command is SendPagePause);
        Assert.DoesNotContain(compensated.Commands, command => command is ScheduleTimer { Owner: "pause" });
        AssertTail(compensated.Commands);

        var (timedOut, _) = Started();
        var timer = timedOut.Handle(new LaunchApp("netflix")).Commands.OfType<ScheduleTimer>().Single();
        timedOut.Handle(new TimerElapsed(timer.TimerId));
        var late = timedOut.Handle(new AppWindowAttached("netflix", NetflixHwnd, NetflixPid, Adopted: false));
        Assert.DoesNotContain(late.Commands, command => command is SendPagePause or ScheduleTimer);

        var (failing, _) = Started();
        Foreground(failing, "netflix");
        var failed = failing.Handle(new CdpLost("netflix"));
        Assert.DoesNotContain(failed.Commands, command => command is SendPagePause or ScheduleTimer);
        Assert.NotNull(launch.Snapshot);
    }
}
