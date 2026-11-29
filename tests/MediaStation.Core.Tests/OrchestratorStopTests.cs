using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

public class OrchestratorStopTests
{
    // ── Zamknięcie i restart: Background → Stopping → NotRunning | Starting ────

    [Theory]
    [InlineData("foreground", false)]
    [InlineData("foreground", true)]
    [InlineData("starting", false)]
    [InlineData("starting", true)]
    public void Close_or_restart_in_background_is_ignored_while_another_app_is_active(string other, bool restart)
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        var last = other == "foreground"
            ? Foreground(orchestrator, "plex")
            : Assert.IsType<ShellSnapshot>(orchestrator.Handle(new LaunchApp("plex")).Snapshot);

        var result = orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix"));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        var next = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        Assert.Equal(last.Rev + 1, next.Rev);
        Assert.Equal(last.Apps.Select(app => app.State), next.Apps.Select(app => app.State));
        Assert.Equal(AppLifecycleState.Background, StateOf(next, "netflix"));
        Assert.Equal(
            other == "foreground" ? AppLifecycleState.Foreground : AppLifecycleState.Starting,
            StateOf(next, "plex"));
    }

    [Fact]
    public void Close_app_in_background_moves_to_stopping_and_prepares_the_page_with_stop_timeout()
    {
        var (orchestrator, _) = Started();
        var background = Background(orchestrator, "netflix");

        var result = orchestrator.Handle(new CloseApp("netflix"));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new UnmuteProcessTree(18, 4321), command),
            command => Assert.Equal(new SendPagePrepareClose(20, "netflix", AppFailed: false, AdoptionPending: false), command),
            command => Assert.Equal(new ScheduleTimer(21, 3, "close", T0.AddSeconds(3)), command),
            command => Assert.Equal(new ScheduleTimer(22, 4, "netflix", T0.AddSeconds(45)), command));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(background.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.Stopping, StateOf(snapshot, "netflix"));
    }

    [Fact]
    public void Command_completed_for_stop_moves_to_not_running_and_cancels_stop_timeout()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        var close = orchestrator.Handle(new CloseApp("netflix"));
        var stopping = Assert.IsType<ShellSnapshot>(close.Snapshot);
        ConfirmClose(orchestrator, close);

        var result = orchestrator.Handle(new CommandCompleted(19));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new ForgetProcessTree(24, 4321), command),
            command => Assert.Equal(new CancelTimer(25, 4), command),
            command => AssertManaged(command, 26, 2));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(stopping.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, "netflix"));
    }

    [Fact]
    public void Process_exited_in_stopping_moves_to_not_running_and_cancels_stop_timeout()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        var close = orchestrator.Handle(new CloseApp("netflix"));
        var stopping = Assert.IsType<ShellSnapshot>(close.Snapshot);
        ConfirmClose(orchestrator, close);

        var result = orchestrator.Handle(new ProcessExited("netflix"));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new ForgetProcessTree(24, 4321), command),
            command => Assert.Equal(new CancelTimer(25, 4), command),
            command => AssertManaged(command, 26, 2));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(stopping.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.NotRunning, StateOf(snapshot, "netflix"));

        // Korelacja stopu jest już zużyta: spóźniony wynik komendy nie zmienia stanu drugi raz.
        var late = orchestrator.Handle(new CommandCompleted(19));
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
    }

    [Fact]
    public void Restart_app_in_background_moves_to_stopping_and_prepares_the_page_with_stop_timeout()
    {
        var (orchestrator, _) = Started();
        var background = Background(orchestrator, "netflix");

        var result = orchestrator.Handle(new RestartApp("netflix"));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new UnmuteProcessTree(18, 4321), command),
            command => Assert.Equal(new SendPagePrepareClose(20, "netflix", AppFailed: false, AdoptionPending: false), command),
            command => Assert.Equal(new ScheduleTimer(21, 3, "close", T0.AddSeconds(3)), command),
            command => Assert.Equal(new ScheduleTimer(22, 4, "netflix", T0.AddSeconds(45)), command));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(background.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.Stopping, StateOf(snapshot, "netflix"));
    }

    [Fact]
    public void Command_completed_for_stop_restarts_app_in_starting()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        var restart = orchestrator.Handle(new RestartApp("netflix"));
        var stopping = Assert.IsType<ShellSnapshot>(restart.Snapshot);
        ConfirmClose(orchestrator, restart);

        var result = orchestrator.Handle(new CommandCompleted(19));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new ForgetProcessTree(24, 4321), command),
            command => Assert.Equal(new StartApp(25, "netflix"), command),
            command => Assert.Equal(new ScheduleTimer(26, 5, "netflix", T0.AddSeconds(30)), command),
            command => Assert.Equal(new CancelTimer(27, 4), command),
            command => AssertManaged(command, 28, 2));
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(stopping.Rev + 1, snapshot.Rev);
        Assert.Equal(AppLifecycleState.Starting, StateOf(snapshot, "netflix"));

        var attached = orchestrator.Handle(new AppWindowAttached("netflix", 0x99, 7, Adopted: false));
        Assert.Collection(
            attached.Commands,
            command => Assert.Equal(new ActivateWindow(29, 0x99), command),
            command => Assert.Equal(new UnmuteProcessTree(30, 7), command),
            command => Assert.Equal(
                new SetInputRouting(31, InputMode.App, AppType.Web, PointerPolicy.Blocked, 4),
                command),
            command => Assert.Equal(new CancelTimer(32, 5), command),
            command => AssertManaged(command, 33, 3, (0x99, 7)));
        Assert.Equal(AppLifecycleState.Foreground, StateOf(Assert.IsType<ShellSnapshot>(attached.Snapshot), "netflix"));
    }

    /// <summary>
    /// Restart jest decyzją podjętą przy <c>RestartApp</c>, więc Home albo wybudzenie w trakcie <c>Stopping</c>
    /// jest nowsze: po potwierdzonym stopie okno restartowanej aplikacji dostaje kompensację, a shell zostaje
    /// na wierzchu. Id z chwili decyzji, nie z potwierdzenia stopu, jest tym, co przesądza.
    /// </summary>
    [Theory]
    [InlineData("home")]
    [InlineData("resumed")]
    public void Restart_decided_before_home_or_wake_in_stopping_loses_its_window(string newer)
    {
        var (orchestrator, _) = Started();
        const int shift = 1; // Home and the wake each send one ShowShell, so the later numbers move by one in both cases.
        Background(orchestrator, "netflix");
        var restart = orchestrator.Handle(new RestartApp("netflix"));

        if (newer == "home")
        {
            var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 3));
            Assert.IsType<ShowShell>(Assert.Single(home.Commands));
            Assert.NotNull(home.Snapshot);
        }
        else
        {
            var resumed = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
            Assert.IsType<ShowShell>(Assert.Single(resumed.Commands));
            Assert.Equal(
                new FocusRequest(FocusRequest.DefaultTarget, 2),
                Assert.IsType<ShellSnapshot>(resumed.Snapshot).FocusRequest);
        }

        // Wynik strony po nowszej decyzji też tylko wypuszcza stop: kompensacja zależy od `transitionId` z chwili restartu.
        ConfirmClose(orchestrator, restart);
        var stopped = orchestrator.Handle(new CommandCompleted(19));

        Assert.Collection(
            stopped.Commands,
            command => Assert.Equal(new ForgetProcessTree(24 + shift, 4321), command),
            command => Assert.Equal(new StartApp(25 + shift, "netflix"), command),
            command => Assert.Equal(new ScheduleTimer(26 + shift, 5, "netflix", T0.AddSeconds(30)), command),
            command => Assert.Equal(new CancelTimer(27 + shift, 4), command),
            command => AssertManaged(command, 28 + shift, 2));
        var starting = Assert.IsType<ShellSnapshot>(stopped.Snapshot);
        Assert.Equal(AppLifecycleState.Starting, StateOf(starting, "netflix"));

        var attached = orchestrator.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        Assert.Collection(
            attached.Commands,
            command => Assert.Equal(new MuteProcessTree(29 + shift, 4321), command),
            command => Assert.Equal(new MinimizeWindow(30 + shift, 0x1A2B), command),
            command => Assert.Equal(new CancelTimer(31 + shift, 5), command),
            command => AssertManaged(command, 32 + shift, 3, (0x1A2B, 4321)));
        var background = Assert.IsType<ShellSnapshot>(attached.Snapshot);
        Assert.Equal(AppLifecycleState.Background, StateOf(background, "netflix"));
        Assert.Equal(starting.FocusRequest, background.FocusRequest);
    }

    [Fact]
    public void Process_exited_in_stopping_restarts_app_in_starting()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        ConfirmClose(orchestrator, orchestrator.Handle(new RestartApp("netflix")));

        var result = orchestrator.Handle(new ProcessExited("netflix"));

        Assert.Collection(
            result.Commands,
            command => Assert.Equal(new ForgetProcessTree(24, 4321), command),
            command => Assert.Equal(new StartApp(25, "netflix"), command),
            command => Assert.Equal(new ScheduleTimer(26, 5, "netflix", T0.AddSeconds(30)), command),
            command => Assert.Equal(new CancelTimer(27, 4), command),
            command => AssertManaged(command, 28, 2));
        Assert.Equal(AppLifecycleState.Starting, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "netflix"));

        // Korelacja stopu jest już zużyta: spóźniony wynik komendy nie startuje aplikacji drugi raz.
        var late = orchestrator.Handle(new CommandCompleted(19));
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
    }

    /// <summary>
    /// J4 (story 6.7): BrowserHost potwierdza stop dwoma faktami, <see cref="ProcessExited"/> i potem
    /// <see cref="CommandCompleted"/>. Restart z <c>Failed</c> startuje aplikację dokładnie raz; drugi fakt nie daje
    /// komend ani snapshotu, a kafelek zostaje w <c>Starting</c>.
    /// </summary>
    [Theory]
    [InlineData("cdpLost")]
    [InlineData("pageVersionRejected")]
    public void Restart_from_failed_with_both_stop_facts_starts_the_app_once_and_stays_starting(string failure)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        Event fact = failure == "cdpLost" ? new CdpLost("netflix") : new PageVersionRejected("netflix", 2);
        var failed = orchestrator.Handle(fact);
        Assert.Equal(AppLifecycleState.Failed, StateOf(Assert.IsType<ShellSnapshot>(failed.Snapshot), "netflix"));
        var restart = orchestrator.Handle(new RestartApp("netflix"));
        var stop = Assert.Single(ConfirmClose(orchestrator, restart).Commands.OfType<StopApp>());

        var exited = orchestrator.Handle(new ProcessExited("netflix"));
        var completed = orchestrator.Handle(new CommandCompleted(stop.CmdId));

        Assert.Single(exited.Commands.OfType<StartApp>());
        var starting = Assert.IsType<ShellSnapshot>(exited.Snapshot);
        Assert.Equal(AppLifecycleState.Starting, StateOf(starting, "netflix"));
        Assert.Empty(completed.Commands);
        Assert.Null(completed.Snapshot);
        var next = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        Assert.Equal(starting.Rev + 1, next.Rev);
        Assert.Equal(AppLifecycleState.Starting, StateOf(next, "netflix"));
    }

    /// <summary>Bez <c>RootPid</c> (Failed po timeoucie startu, przed attach) nie ma czego odciszać: <c>prepareClose</c> idzie pierwszy.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Close_or_restart_without_root_pid_sends_prepare_close_first_without_unmute(bool restart)
    {
        var time = new FakeTimeProvider(T0);
        var (orchestrator, _) = Started(time);
        orchestrator.Handle(new LaunchApp("netflix"));
        time.Advance(TimeSpan.FromSeconds(30));
        var failed = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new TimerElapsed(1)).Snapshot);
        Assert.Equal(AppLifecycleState.Failed, StateOf(failed, "netflix"));

        var result = orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix"));

        Assert.IsType<SendPagePrepareClose>(result.Commands[0]);
        Assert.DoesNotContain(result.Commands, command => command is UnmuteProcessTree);
        Assert.Equal(AppLifecycleState.Stopping, StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), "netflix"));
    }

    [Theory]
    [InlineData("notRunning", false)]
    [InlineData("notRunning", true)]
    [InlineData("starting", false)]
    [InlineData("starting", true)]
    [InlineData("foreground", false)]
    [InlineData("foreground", true)]
    [InlineData("stopping", false)]
    [InlineData("stopping", true)]
    public void Close_or_restart_outside_background_is_ignored(string state, bool restart)
    {
        var (orchestrator, started) = Started();
        var last = started;
        switch (state)
        {
            case "starting":
                last = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new LaunchApp("netflix")).Snapshot);
                break;
            case "foreground":
                last = Foreground(orchestrator, "netflix");
                break;
            case "stopping":
                Background(orchestrator, "netflix");
                last = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new CloseApp("netflix")).Snapshot);
                break;
        }

        var result = orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix"));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        var ignored = Assert.IsType<IgnoredIntent>(result.IgnoredIntent);
        Assert.Equal((restart ? "RestartApp" : "CloseApp", "netflix"), (ignored.Intent, ignored.AppId));
        Assert.Contains("nie pozwala na zatrzymanie", ignored.Reason);
        var next = Assert.IsType<ShellSnapshot>(orchestrator.Handle(new OrchestratorStarted()).Snapshot);
        Assert.Equal(last.Rev + 1, next.Rev);
        Assert.Equal(last.Apps.Select(app => app.State), next.Apps.Select(app => app.State));
    }

    [Theory]
    [InlineData(false, "CloseApp")]
    [InlineData(true, "RestartApp")]
    public void Close_or_restart_with_unknown_app_id_is_ignored_with_intent(bool restart, string name)
    {
        var (orchestrator, _) = Started();

        var result = orchestrator.Handle(restart ? new RestartApp("nope") : new CloseApp("nope"));

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
        Assert.Equal(new IgnoredIntent(name, "nope", "nieznany appId"), result.IgnoredIntent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Close_or_restart_while_another_app_is_active_is_ignored_with_intent(bool restart)
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        Foreground(orchestrator, "plex");

        var result = orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix"));

        var ignored = Assert.IsType<IgnoredIntent>(result.IgnoredIntent);
        Assert.Equal("inna aplikacja jest aktywna", ignored.Reason);
    }
}
