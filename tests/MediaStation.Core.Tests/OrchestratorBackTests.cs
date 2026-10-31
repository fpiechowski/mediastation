using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Back w aplikacji <c>web</c> (AD-7, AD-8): wysłanie, czekanie, termin, wyjście na ekran główny i domknięcie.</summary>
public class OrchestratorBackTests
{
    private const long ShellHwnd = 0x500;
    private const long NetflixHwnd = 0x1A2B;
    private const int NetflixPid = 4321;

    private sealed class FakeLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorBackTests.ShellHwnd;
    }

    private static Action Press(ActionKind kind = ActionKind.Back, ActionPhase phase = ActionPhase.Press) =>
        new(kind, phase, ActionSource.Remote, 5);

    private static CoreOrchestrator OnNetflix(TimeProvider? time = null)
    {
        var (orchestrator, _) = Started(time);
        Foreground(orchestrator, "netflix");
        return orchestrator;
    }

    /// <summary>Back wysłany do strony: jego <c>cmdId</c> i <c>timerId</c> terminu.</summary>
    private static (long CmdId, long TimerId) SendBack(CoreOrchestrator orchestrator)
    {
        var result = orchestrator.Handle(Press());
        var send = Assert.IsType<SendPageBack>(result.Commands[0]);
        var timer = Assert.IsType<ScheduleTimer>(result.Commands[1]);
        return (send.CmdId, timer.TimerId);
    }

    private static void AssertNothing(OrchestratorResult result)
    {
        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
        Assert.Null(result.BackResolved);
    }

    /// <summary>Sekwencja Home: te same komendy w tej samej kolejności, stan <c>Background</c> i Action <c>home</c> dla Shell.</summary>
    private static void AssertHomeSequence(OrchestratorResult result, IEnumerable<Command> commands)
    {
        Assert.Collection(
            commands,
            command => Assert.Equal(NetflixPid, Assert.IsType<MuteProcessTree>(command).RootPid),
            command => Assert.Equal(NetflixHwnd, Assert.IsType<MinimizeWindow>(command).Hwnd),
            command => Assert.IsType<ShowShell>(command),
            command => Assert.Equal(InputMode.Shell, Assert.IsType<SetInputRouting>(command).Mode));
        Assert.Equal(AppLifecycleState.Background, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "netflix"));
        var home = Assert.Single(result.Actions);
        Assert.Equal(ActionKind.Home, home.Kind);
        Assert.Equal(ActionPhase.Press, home.Phase);
        Assert.Equal(ActionSource.Remote, home.Source);
    }

    // ── Wysłanie ──────────────────────────────────────────────────────────────

    [Fact]
    public void Back_in_web_sends_one_page_back_and_one_timer_at_now_plus_500_ms_without_shell_actions_or_snapshot()
    {
        var time = new FakeTimeProvider(T0);
        var orchestrator = OnNetflix(time);
        time.Advance(TimeSpan.FromSeconds(3));

        var result = orchestrator.Handle(Press());

        Assert.Equal(2, result.Commands.Count);
        var send = Assert.IsType<SendPageBack>(result.Commands[0]);
        Assert.Equal("netflix", send.AppId);
        var timer = Assert.IsType<ScheduleTimer>(result.Commands[1]);
        Assert.Equal("back", timer.Owner);
        Assert.Equal(T0.AddSeconds(3).AddMilliseconds(500), timer.Due);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
        Assert.Null(result.BackResolved);
    }

    [Theory]
    [InlineData(ActionPhase.Long)]
    [InlineData(ActionPhase.Repeat)]
    public void Other_phases_of_back_do_nothing(ActionPhase phase)
    {
        var orchestrator = OnNetflix();

        AssertNothing(orchestrator.Handle(Press(phase: phase)));
    }

    [Fact]
    public void Back_in_native_does_nothing_as_before()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "plex");

        AssertNothing(orchestrator.Handle(Press()));
    }

    [Fact]
    public void Back_in_moonlight_does_nothing_as_before()
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        Foreground(orchestrator, "moonlight-pc");

        AssertNothing(orchestrator.Handle(Press()));
    }

    [Fact]
    public void Back_in_shell_goes_to_shell_without_commands()
    {
        var (orchestrator, _) = Started();
        var back = Press();

        var result = orchestrator.Handle(back);

        Assert.Equal([back], result.Actions);
        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void Back_with_the_app_in_background_goes_to_shell_without_commands()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        var back = Press();

        var result = orchestrator.Handle(back);

        Assert.Equal([back], result.Actions);
        Assert.Empty(result.Commands);
    }

    [Fact]
    public void Second_back_while_waiting_does_nothing_and_the_first_deadline_stays()
    {
        var time = new FakeTimeProvider(T0);
        var orchestrator = OnNetflix(time);
        var (_, timerId) = SendBack(orchestrator);
        time.Advance(TimeSpan.FromMilliseconds(400));

        AssertNothing(orchestrator.Handle(Press()));

        var exit = orchestrator.Handle(new TimerElapsed(timerId));
        Assert.Equal(BackOutcome.Timeout, exit.BackResolved!.Outcome);
    }

    // ── Odpowiedź strony ──────────────────────────────────────────────────────

    [Fact]
    public void Handled_cancels_the_deadline_without_a_state_change_and_the_next_back_goes_again()
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);

        var result = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, true));

        Assert.Equal(timerId, Assert.IsType<CancelTimer>(Assert.Single(result.Commands)).TimerId);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal(new BackResolved("netflix", cmdId, BackOutcome.Handled), result.BackResolved);

        var (next, _) = SendBack(orchestrator);
        Assert.True(next > cmdId);
    }

    [Fact]
    public void Not_handled_cancels_the_deadline_then_runs_the_home_sequence()
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);

        var result = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));

        Assert.Equal(timerId, Assert.IsType<CancelTimer>(result.Commands[0]).TimerId);
        AssertHomeSequence(result, result.Commands.Skip(1));
        Assert.Equal(new BackResolved("netflix", cmdId, BackOutcome.NotHandled), result.BackResolved);
    }

    [Fact]
    public void Exit_is_the_same_sequence_as_the_home_key()
    {
        var byHome = OnNetflix();
        var home = byHome.Handle(Press(ActionKind.Home));
        var byBack = OnNetflix();
        var (cmdId, _) = SendBack(byBack);

        var exit = byBack.Handle(new PageBackAnswered("netflix", cmdId, false));

        Assert.Equal(home.Commands.Select(command => command.GetType()), exit.Commands.Skip(1).Select(command => command.GetType()));
        Assert.Equal(home.Actions.Select(action => action.Kind), exit.Actions.Select(action => action.Kind));
        Assert.Equal(StateOf(home.Snapshot!, "netflix"), StateOf(exit.Snapshot!, "netflix"));
    }

    [Fact]
    public void After_the_exit_arrows_go_to_the_shell()
    {
        var orchestrator = OnNetflix();
        var (cmdId, _) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));
        var right = Press(ActionKind.Right);

        Assert.Equal([right], orchestrator.Handle(right).Actions);
    }

    [Fact]
    public void Back_after_returning_from_the_exit_sends_again()
    {
        var orchestrator = OnNetflix();
        var (cmdId, _) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));
        orchestrator.Handle(new LaunchApp("netflix"));

        var (next, _) = SendBack(orchestrator);

        Assert.True(next > cmdId);
    }

    [Fact]
    public void Exit_invalidates_a_pending_foreground_observation_like_home()
    {
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        Foreground(orchestrator, "netflix", NetflixHwnd);
        var (cmdId, _) = SendBack(orchestrator);
        var observed = orchestrator.Handle(new ForegroundChanged(NetflixHwnd, NetflixPid));
        var settle = Assert.Single(observed.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == "foreground");

        var exit = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));

        Assert.Contains(exit.Commands, command => command is CancelTimer cancel && cancel.TimerId == settle.TimerId);
        Assert.Equal(AppLifecycleState.Background, StateOf(exit.Snapshot!, "netflix"));
    }

    // ── Termin ────────────────────────────────────────────────────────────────

    [Fact]
    public void Deadline_of_the_current_back_runs_the_home_sequence_without_cancelling_itself()
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);

        var result = orchestrator.Handle(new TimerElapsed(timerId));

        AssertHomeSequence(result, result.Commands);
        Assert.Equal(new BackResolved("netflix", cmdId, BackOutcome.Timeout), result.BackResolved);
    }

    [Fact]
    public void Deadline_on_the_scheduler_does_not_fire_at_499_ms_and_fires_at_500_ms()
    {
        var time = new FakeTimeProvider(T0);
        var posted = new List<IOrchestratorMessage>();
        using var scheduler = new TimerScheduler(time, posted.Add);
        var orchestrator = OnNetflix(time);

        foreach (var timer in orchestrator.Handle(Press()).Commands.OfType<TimerCommand>())
        {
            scheduler.Execute(timer);
        }

        time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.Empty(posted);

        time.Advance(TimeSpan.FromMilliseconds(1));
        var elapsed = Assert.IsType<TimerElapsed>(Assert.Single(posted));

        var result = orchestrator.Handle(elapsed);

        AssertHomeSequence(result, result.Commands);
        Assert.Equal(BackOutcome.Timeout, result.BackResolved!.Outcome);
    }

    [Fact]
    public void Handled_on_the_scheduler_leaves_no_deadline()
    {
        var time = new FakeTimeProvider(T0);
        var posted = new List<IOrchestratorMessage>();
        using var scheduler = new TimerScheduler(time, posted.Add);
        var orchestrator = OnNetflix(time);
        var sent = orchestrator.Handle(Press());
        foreach (var timer in sent.Commands.OfType<TimerCommand>())
        {
            scheduler.Execute(timer);
        }

        var cmdId = Assert.IsType<SendPageBack>(sent.Commands[0]).CmdId;
        foreach (var timer in orchestrator.Handle(new PageBackAnswered("netflix", cmdId, true)).Commands.OfType<TimerCommand>())
        {
            scheduler.Execute(timer);
        }

        time.Advance(TimeSpan.FromSeconds(1));

        Assert.Empty(posted);
    }

    // ── Spóźnione odpowiedzi i timery ─────────────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Answer_after_the_deadline_only_leaves_a_log_entry(bool handled)
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);
        orchestrator.Handle(new TimerElapsed(timerId));

        var late = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, handled));

        Assert.Empty(late.Commands);
        Assert.Empty(late.Actions);
        Assert.Null(late.Snapshot);
        Assert.Equal(new BackResolved("netflix", cmdId, BackOutcome.StaleAnswer), late.BackResolved);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Answer_to_the_previous_back_leaves_the_new_wait_alive(bool handled)
    {
        var orchestrator = OnNetflix();
        var (oldCmd, _) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", oldCmd, true));
        var (newCmd, newTimer) = SendBack(orchestrator);

        var stale = orchestrator.Handle(new PageBackAnswered("netflix", oldCmd, handled));

        Assert.Empty(stale.Commands);
        Assert.Null(stale.Snapshot);
        Assert.Equal(new BackResolved("netflix", oldCmd, BackOutcome.StaleAnswer), stale.BackResolved);

        var answered = orchestrator.Handle(new PageBackAnswered("netflix", newCmd, true));
        Assert.Equal(newTimer, Assert.IsType<CancelTimer>(Assert.Single(answered.Commands)).TimerId);
        Assert.Equal(BackOutcome.Handled, answered.BackResolved!.Outcome);
    }

    [Fact]
    public void Answer_to_the_previous_back_leaves_the_new_deadline_alive()
    {
        var orchestrator = OnNetflix();
        var (oldCmd, _) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", oldCmd, true));
        var (newCmd, newTimer) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", oldCmd, false));

        var exit = orchestrator.Handle(new TimerElapsed(newTimer));

        Assert.Equal(new BackResolved("netflix", newCmd, BackOutcome.Timeout), exit.BackResolved);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Answer_of_another_app_with_the_current_cmd_id_changes_nothing(bool handled)
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);

        var other = orchestrator.Handle(new PageBackAnswered("plex", cmdId, handled));

        Assert.Empty(other.Commands);
        Assert.Null(other.Snapshot);
        Assert.Empty(other.Actions);

        var exit = orchestrator.Handle(new TimerElapsed(timerId));
        Assert.Equal(new BackResolved("netflix", cmdId, BackOutcome.Timeout), exit.BackResolved);
    }

    [Fact]
    public void Answer_with_nothing_waiting_is_a_stale_answer()
    {
        var orchestrator = OnNetflix();

        var result = orchestrator.Handle(new PageBackAnswered("netflix", 999, false));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        Assert.Equal(BackOutcome.StaleAnswer, result.BackResolved!.Outcome);
    }

    [Fact]
    public void Late_timer_after_handled_does_nothing()
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", cmdId, true));

        AssertNothing(orchestrator.Handle(new TimerElapsed(timerId)));
    }

    [Fact]
    public void Late_deadline_of_the_previous_back_leaves_the_new_wait_alive()
    {
        var orchestrator = OnNetflix();
        var (oldCmd, oldTimer) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", oldCmd, true));
        var (newCmd, newTimer) = SendBack(orchestrator);

        AssertNothing(orchestrator.Handle(new TimerElapsed(oldTimer)));

        var exit = orchestrator.Handle(new TimerElapsed(newTimer));
        Assert.Equal(new BackResolved("netflix", newCmd, BackOutcome.Timeout), exit.BackResolved);
    }

    [Fact]
    public void Stop_timeout_of_another_app_while_waiting_reaches_its_owner_and_the_wait_stays()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "plex", 0x2B3C);
        var stop = Assert.Single(orchestrator.Handle(new CloseApp("plex")).Commands.OfType<ScheduleTimer>());
        Foreground(orchestrator, "netflix");
        var (cmdId, timerId) = SendBack(orchestrator);

        var stopped = orchestrator.Handle(new TimerElapsed(stop.TimerId));

        Assert.Equal(AppLifecycleState.Failed, StateOf(stopped.Snapshot!, "plex"));
        Assert.Equal(AppLifecycleState.Foreground, StateOf(stopped.Snapshot!, "netflix"));
        Assert.Null(stopped.BackResolved);
        Assert.DoesNotContain(stopped.Commands, command => command is ShowShell || (command is CancelTimer cancel && cancel.TimerId == timerId));

        var exit = orchestrator.Handle(new TimerElapsed(timerId));
        Assert.Equal(new BackResolved("netflix", cmdId, BackOutcome.Timeout), exit.BackResolved);
    }

    [Fact]
    public void Second_answer_to_the_same_back_is_stale()
    {
        var orchestrator = OnNetflix();
        var (cmdId, _) = SendBack(orchestrator);
        orchestrator.Handle(new PageBackAnswered("netflix", cmdId, true));

        var second = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));

        Assert.Empty(second.Commands);
        Assert.Equal(BackOutcome.StaleAnswer, second.BackResolved!.Outcome);
    }

    // ── Domknięcie ────────────────────────────────────────────────────────────

    [Fact]
    public void Home_while_waiting_runs_the_sequence_once_and_cancels_the_deadline_and_a_late_answer_does_nothing()
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);
        var press = Press(ActionKind.Home);

        var home = orchestrator.Handle(press);

        Assert.Equal(timerId, Assert.IsType<CancelTimer>(home.Commands[^1]).TimerId);
        Assert.Single(home.Commands.OfType<ShowShell>());
        Assert.Single(home.Commands.OfType<MuteProcessTree>());
        Assert.Equal([press], home.Actions);
        Assert.Equal(AppLifecycleState.Background, StateOf(home.Snapshot!, "netflix"));
        Assert.Null(home.BackResolved);

        var late = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
        Assert.Equal(BackOutcome.StaleAnswer, late.BackResolved!.Outcome);
        AssertNothing(orchestrator.Handle(new TimerElapsed(timerId)));
    }

    public static TheoryData<string, IOrchestratorMessage> Departures() => new()
    {
        { "crash", new ProcessExited("netflix") },
        { "cdp", new CdpLost("netflix") },
        { "wersja strony", new PageVersionRejected("netflix", 2) },
        { "wybudzenie", new SystemResumed("PBT_APMRESUMEAUTOMATIC") },
    };

    [Theory]
    [MemberData(nameof(Departures))]
    public void Leaving_while_waiting_cancels_the_deadline_without_a_second_home(string name, IOrchestratorMessage message)
    {
        Assert.NotEmpty(name);
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);

        var left = orchestrator.Handle(message);

        Assert.Equal(timerId, Assert.Single(left.Commands.OfType<CancelTimer>(), cancel => cancel.TimerId == timerId).TimerId);
        Assert.NotEqual(AppLifecycleState.Foreground, StateOf(left.Snapshot!, "netflix"));
        Assert.Empty(left.Actions);

        var late = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
        Assert.Empty(late.Actions);
        Assert.Equal(BackOutcome.StaleAnswer, late.BackResolved!.Outcome);

        var timer = orchestrator.Handle(new TimerElapsed(timerId));
        Assert.Empty(timer.Commands);
        Assert.Null(timer.Snapshot);
        Assert.Empty(timer.Actions);
    }

    [Fact]
    public void External_switch_to_the_shell_while_waiting_cancels_the_deadline_without_a_second_home()
    {
        var time = new FakeTimeProvider(T0);
        var orchestrator = new CoreOrchestrator(TwoApps(), time, new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new LaunchApp("netflix"));
        foreach (var window in orchestrator.Handle(new AppWindowAttached("netflix", NetflixHwnd, NetflixPid)).Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }

        var (cmdId, timerId) = SendBack(orchestrator);
        var settle = Assert.Single(orchestrator.Handle(new ForegroundChanged(ShellHwnd, 10)).Commands.OfType<ScheduleTimer>(), timer => timer.Owner == "foreground");

        var switched = orchestrator.Handle(new TimerElapsed(settle.TimerId));

        Assert.Equal(new ForegroundSwitch(ForegroundOwner.Shell, null, switched.ForegroundSwitch!.TransitionId), switched.ForegroundSwitch);
        Assert.Equal(timerId, Assert.Single(switched.Commands.OfType<CancelTimer>(), cancel => cancel.TimerId == timerId).TimerId);
        Assert.DoesNotContain(switched.Commands, command => command is ShowShell);
        Assert.Empty(switched.Actions);

        var late = orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false));
        Assert.Empty(late.Commands);
        Assert.Equal(BackOutcome.StaleAnswer, late.BackResolved!.Outcome);
    }

    // `CloseApp` działa tylko w tle, więc na pierwszym planie nic nie opuszcza: czekanie żyje dalej. Prawdziwe zamknięcie idzie przez Home, które już je domyka.
    [Fact]
    public void Close_ignored_in_foreground_leaves_the_wait_and_after_home_it_only_closes()
    {
        var orchestrator = OnNetflix();
        var (cmdId, timerId) = SendBack(orchestrator);

        var ignored = orchestrator.Handle(new CloseApp("netflix"));

        Assert.NotNull(ignored.IgnoredIntent);
        Assert.DoesNotContain(ignored.Commands, command => command is CancelTimer);

        orchestrator.Handle(Press(ActionKind.Home));
        var closed = orchestrator.Handle(new CloseApp("netflix"));

        Assert.DoesNotContain(closed.Commands, command => command is CancelTimer cancel && cancel.TimerId == timerId);
        Assert.Empty(orchestrator.Handle(new PageBackAnswered("netflix", cmdId, false)).Commands);
    }

    [Fact]
    public void Back_after_a_closed_wait_sends_again()
    {
        var orchestrator = OnNetflix();
        var (cmdId, _) = SendBack(orchestrator);
        orchestrator.Handle(Press(ActionKind.Home));
        orchestrator.Handle(new LaunchApp("netflix"));

        var (next, _) = SendBack(orchestrator);

        Assert.True(next > cmdId);
    }
}
