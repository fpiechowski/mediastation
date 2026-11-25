using MediaStation.Core.Contracts;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using OrchestratorResult = MediaStation.Core.Orchestrator.OrchestratorResult;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 12.12 (AD-10, AD-14, R4): a <c>web</c> app adopted without a <see cref="PageSessionReady"/> since carries
/// <c>adoptionPending: true</c> in every <c>SendPage*</c> command (<see cref="SendPageAction"/>, <see cref="SendPageBack"/>, <see cref="SendPagePause"/>,
/// <see cref="SendPagePrepareClose"/>, <see cref="SendPageOsk"/>), so the host logs a page it cannot reach as <c>info</c>. <see cref="PageSessionReady"/>, a stop and <c>Failed</c> clear it; <c>appFailed</c> wins.
/// </summary>
public class OrchestratorAdoptionPendingTests
{
    private static Action Act(ActionKind kind) => new(kind, ActionPhase.Press, ActionSource.Remote, 1);

    /// <summary>The state of <paramref name="appId"/> in the step's snapshot (a second <see cref="OrchestratorStarted"/> would reset the input mode).</summary>
    private static AppLifecycleState StateAfter(OrchestratorResult result, string appId = "netflix") =>
        StateOf(Assert.IsType<ShellSnapshot>(result.Snapshot), appId);

    private static CoreOrchestrator Adopted(string appId = "netflix")
    {
        var (orchestrator, _) = Started();
        Assert.Equal(AppLifecycleState.Background, StateAfter(orchestrator.Handle(new AppWindowAttached(appId, 0x1A2B, 4321, Adopted: true)), appId));
        return orchestrator;
    }

    private static SendPagePrepareClose PrepareOf(OrchestratorResult result) =>
        Assert.Single(result.Commands.OfType<SendPagePrepareClose>());

    private static SendPageAction KeyOf(CoreOrchestrator orchestrator, ActionKind kind = ActionKind.Up) =>
        Assert.IsType<SendPageAction>(Assert.Single(orchestrator.Handle(Act(kind)).Commands));

    /// <summary>Home from <c>Foreground</c> with the page's <c>pause</c> answered: the tile is <c>Background</c> and nothing waits.</summary>
    private static void Home(CoreOrchestrator orchestrator, string appId = "netflix")
    {
        var home = orchestrator.Handle(Act(ActionKind.Home));
        Assert.Equal(AppLifecycleState.Background, StateAfter(home, appId));
        ConfirmPause(orchestrator, home);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Close_or_restart_after_adoption_before_the_session_is_ready_carries_adoption_pending(bool restart)
    {
        var orchestrator = Adopted();

        var prepare = PrepareOf(orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix")));

        Assert.True(prepare.AdoptionPending);
        Assert.False(prepare.AppFailed);
    }

    [Fact]
    public void Keys_after_adoption_and_ok_on_the_tile_carry_adoption_pending_until_the_session_is_ready()
    {
        var orchestrator = Adopted();
        Assert.Equal(AppLifecycleState.Foreground, StateAfter(orchestrator.Handle(new LaunchApp("netflix"))));

        Assert.True(KeyOf(orchestrator, ActionKind.Ok).AdoptionPending);
        Assert.True(KeyOf(orchestrator, ActionKind.Down).AdoptionPending);

        // A ready session in Foreground clears the flag too: it does not wait for Background.
        Assert.IsType<CancelTimer>(Assert.Single(orchestrator.Handle(new PageSessionReady("netflix")).Commands));
        Assert.False(KeyOf(orchestrator).AdoptionPending);

        // Back in Background a close is a failure again.
        Home(orchestrator);
        var prepare = PrepareOf(orchestrator.Handle(new CloseApp("netflix")));
        Assert.False(prepare.AdoptionPending);
        Assert.False(prepare.AppFailed);
    }

    /// <summary>The likely user path: OK on the adopted tile, Home, then Zamknij, all before the page is ready; the flag survives both moves.</summary>
    [Fact]
    public void Launch_and_home_after_adoption_before_the_session_is_ready_keep_adoption_pending_for_the_close()
    {
        var orchestrator = Adopted();
        Assert.Equal(AppLifecycleState.Foreground, StateAfter(orchestrator.Handle(new LaunchApp("netflix"))));
        Home(orchestrator);

        var prepare = PrepareOf(orchestrator.Handle(new CloseApp("netflix")));

        Assert.False(prepare.AppFailed);
        Assert.True(prepare.AdoptionPending);
    }

    /// <summary>DW-189: Home and Back from <c>Foreground</c> before the page is ready carry the flag; after the ready session they do not.</summary>
    [Fact]
    public void Home_and_back_after_adoption_and_ok_on_the_tile_carry_adoption_pending_until_the_session_is_ready()
    {
        var orchestrator = Adopted();
        Assert.Equal(AppLifecycleState.Foreground, StateAfter(orchestrator.Handle(new LaunchApp("netflix"))));

        var back = Assert.Single(orchestrator.Handle(Act(ActionKind.Back)).Commands.OfType<SendPageBack>());
        Assert.True(back.AdoptionPending);
        orchestrator.Handle(new PageBackAnswered("netflix", back.CmdId, Handled: true));

        var home = orchestrator.Handle(Act(ActionKind.Home));
        Assert.True(Assert.Single(home.Commands.OfType<SendPagePause>()).AdoptionPending);
        ConfirmPause(orchestrator, home);

        // OK on the tile again, then the ready session in Foreground: both page commands are failures again.
        Assert.Equal(AppLifecycleState.Foreground, StateAfter(orchestrator.Handle(new LaunchApp("netflix"))));
        Assert.IsType<CancelTimer>(Assert.Single(orchestrator.Handle(new PageSessionReady("netflix")).Commands));
        var backAfter = Assert.Single(orchestrator.Handle(Act(ActionKind.Back)).Commands.OfType<SendPageBack>());
        Assert.False(backAfter.AdoptionPending);
        orchestrator.Handle(new PageBackAnswered("netflix", backAfter.CmdId, Handled: true));
        Assert.False(Assert.Single(orchestrator.Handle(Act(ActionKind.Home)).Commands.OfType<SendPagePause>()).AdoptionPending);
    }

    [Fact]
    public void Start_without_adoption_never_carries_adoption_pending_in_pause_or_back()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        var back = Assert.Single(orchestrator.Handle(Act(ActionKind.Back)).Commands.OfType<SendPageBack>());
        Assert.False(back.AdoptionPending);
        orchestrator.Handle(new PageBackAnswered("netflix", back.CmdId, Handled: true));
        Assert.False(Assert.Single(orchestrator.Handle(Act(ActionKind.Home)).Commands.OfType<SendPagePause>()).AdoptionPending);
    }

    [Fact]
    public void Ready_session_in_background_after_adoption_clears_adoption_pending()
    {
        var orchestrator = Adopted();
        var ready = orchestrator.Handle(new PageSessionReady("netflix"));
        Assert.False(Assert.IsType<SendPagePause>(Assert.Single(ready.Commands.OfType<SendPagePause>())).AdoptionPending);
        ConfirmPause(orchestrator, ready);

        var prepare = PrepareOf(orchestrator.Handle(new CloseApp("netflix")));

        Assert.False(prepare.AdoptionPending);
        Assert.False(prepare.AppFailed);
    }

    [Fact]
    public void Start_without_adoption_never_carries_adoption_pending()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        Assert.False(KeyOf(orchestrator).AdoptionPending);

        Home(orchestrator);
        var prepare = PrepareOf(orchestrator.Handle(new CloseApp("netflix")));

        Assert.False(prepare.AdoptionPending);
        Assert.False(prepare.AppFailed);
    }

    /// <summary>After the window without <c>hello</c> the tile is <c>Failed</c>: the close is 12.7's, with <c>appFailed</c> and without the flag.</summary>
    [Theory]
    [InlineData("cdpLost", false)]
    [InlineData("cdpLost", true)]
    [InlineData("processExited", false)]
    [InlineData("processExited", true)]
    public void Failed_after_adoption_clears_adoption_pending_and_app_failed_wins(string failure, bool restart)
    {
        var orchestrator = Adopted();
        var failed = orchestrator.Handle(failure == "cdpLost" ? new CdpLost("netflix") : new ProcessExited("netflix"));
        Assert.Equal(AppLifecycleState.Failed, StateAfter(failed));

        var prepare = PrepareOf(orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix")));

        Assert.True(prepare.AppFailed);
        Assert.False(prepare.AdoptionPending);
    }

    /// <summary>The stop clears the flag: the next instance after a restart (or a later start) is not an adoption.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stop_after_adoption_clears_adoption_pending_for_the_next_instance(bool restart)
    {
        var orchestrator = Adopted();
        var decision = orchestrator.Handle(restart ? new RestartApp("netflix") : new CloseApp("netflix"));
        Assert.True(PrepareOf(decision).AdoptionPending);
        var released = ConfirmClose(orchestrator, decision);
        var stop = Assert.Single(released.Commands.OfType<StopApp>());
        var stopped = orchestrator.Handle(new CommandCompleted(stop.CmdId));

        if (restart)
        {
            Assert.Equal(AppLifecycleState.Starting, StateAfter(stopped));
            Assert.Equal(AppLifecycleState.Foreground, StateAfter(orchestrator.Handle(new AppWindowAttached("netflix", 0x2B3C, 5555, Adopted: false))));
        }
        else
        {
            Assert.Equal(AppLifecycleState.NotRunning, StateAfter(stopped));
            Assert.Equal(AppLifecycleState.Foreground, StateOf(Foreground(orchestrator, "netflix", 0x2B3C), "netflix"));
        }

        Assert.False(KeyOf(orchestrator).AdoptionPending);
    }

    /// <summary>Only a <c>web</c> app has a page: an adopted native app or Moonlight gets no page command at all.</summary>
    [Fact]
    public void Adoption_of_an_app_without_a_page_sends_no_page_command()
    {
        var orchestrator = Adopted("plex");
        Assert.Equal(AppLifecycleState.Foreground, StateAfter(orchestrator.Handle(new LaunchApp("plex")), "plex"));
        Assert.DoesNotContain(orchestrator.Handle(Act(ActionKind.Up)).Commands, command => command is SendPageAction);

        Home(orchestrator, "plex");
        var close = orchestrator.Handle(new CloseApp("plex"));
        Assert.DoesNotContain(close.Commands, command => command is SendPagePrepareClose);
        Assert.Single(close.Commands.OfType<StopApp>());

        var (moonlight, _) = StartedWith(WebAndMoonlight());
        moonlight.Handle(new AppWindowAttached("moonlight-pc", 0x3C4D, 77, Adopted: false));
        var moonlightClose = moonlight.Handle(new CloseApp("moonlight-pc"));
        Assert.DoesNotContain(moonlightClose.Commands, command => command is SendPagePrepareClose);
        Assert.Single(moonlightClose.Commands.OfType<StopApp>());
    }
}
