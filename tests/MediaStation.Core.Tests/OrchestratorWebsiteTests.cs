using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 2.1: an own website tile in the Orchestrator (AD-26, AD-31): the path of a native app with a Back in its browser.</summary>
public sealed class OrchestratorWebsiteTests
{
    private const string SiteId = "site-0a1b2c3d";
    private const long Hwnd = 0x1A2B;

    private static LoadedConfig Config() => new(
        new AppsConfig([
            new WebApp("netflix", AppCategory.Video, "Netflix", "netflix.png", "netflix", BrowserKind.Edge, 9222),
            new WebsiteApp(SiteId, AppCategory.Video, "Kino", "https://kino.example/"),
        ]),
        new InputConfig([], []),
        new Settings());

    private readonly FakeTimeProvider _time = new(T0);
    private long _press;

    private CoreOrchestrator Start()
    {
        var orchestrator = new CoreOrchestrator(Config(), _time);
        orchestrator.Handle(new OrchestratorStarted());
        return orchestrator;
    }

    private CoreOrchestrator InForeground()
    {
        var orchestrator = Start();
        Foreground(orchestrator, SiteId, Hwnd);
        return orchestrator;
    }

    private OrchestratorResult Press(CoreOrchestrator orchestrator, ActionKind kind) =>
        orchestrator.Handle(new Action(kind, ActionPhase.Press, ActionSource.Remote, ++_press));

    private static void AssertWentHome(OrchestratorResult step)
    {
        Assert.Contains(step.Commands, c => c is MuteProcessTree);
        Assert.Contains(step.Commands, c => c is MinimizeWindow);
        Assert.Contains(step.Commands, c => c is ShowShell);
        Assert.DoesNotContain(step.Commands, c => c is SendPagePause or SendPagePrepareClose);
        Assert.Equal(AppLifecycleState.Background, StateOf(step.Snapshot!, SiteId));
    }

    [Fact]
    public void The_start_goes_to_the_app_row_of_a_website_with_the_pointer_and_no_icon()
    {
        var orchestrator = Start();

        var launch = orchestrator.Handle(new LaunchApp(SiteId));
        var attached = orchestrator.Handle(new AppWindowAttached(SiteId, Hwnd, 4321, Adopted: false));

        Assert.Equal(SiteId, Assert.Single(launch.Commands.OfType<StartApp>()).AppId);
        var routing = Assert.Single(attached.Commands.OfType<SetInputRouting>());
        Assert.Equal((InputMode.App, AppType.Website, PointerPolicy.Allowed), (routing.Mode, routing.AppType!.Value, routing.Pointer));
        var tile = attached.Snapshot!.Apps.Single(a => a.AppId == SiteId);
        Assert.Equal("Kino", tile.Title);
        Assert.Null(tile.Icon);
    }

    [Fact]
    public void Home_mutes_and_minimizes_without_a_pause_message()
    {
        var orchestrator = InForeground();

        AssertWentHome(Press(orchestrator, ActionKind.Home));
    }

    [Fact]
    public void Back_asks_the_browser_and_waits_at_most_500_ms_and_a_second_Back_changes_nothing()
    {
        var orchestrator = InForeground();

        var first = Press(orchestrator, ActionKind.Back);
        var second = Press(orchestrator, ActionKind.Back);

        var back = Assert.Single(first.Commands.OfType<NavigateBack>());
        Assert.Equal(SiteId, back.AppId);
        var timer = Assert.Single(first.Commands.OfType<ScheduleTimer>());
        Assert.Equal(T0 + TimeSpan.FromMilliseconds(500), timer.Due);
        Assert.Equal(2, first.Commands.Count);
        Assert.Null(first.Snapshot);
        Assert.Empty(second.Commands);
    }

    [Fact]
    public void A_step_back_stays_on_the_tile()
    {
        var orchestrator = InForeground();
        var back = Assert.Single(Press(orchestrator, ActionKind.Back).Commands.OfType<NavigateBack>());

        var answered = orchestrator.Handle(new PageBackAnswered(SiteId, back.CmdId, Handled: true));

        Assert.IsType<CancelTimer>(Assert.Single(answered.Commands));
        Assert.Null(answered.Snapshot);
    }

    [Fact]
    public void Back_on_the_first_page_goes_home()
    {
        var orchestrator = InForeground();
        var back = Assert.Single(Press(orchestrator, ActionKind.Back).Commands.OfType<NavigateBack>());

        AssertWentHome(orchestrator.Handle(new PageBackAnswered(SiteId, back.CmdId, Handled: false)));
    }

    [Fact]
    public void Without_an_answer_the_deadline_goes_home_and_a_late_answer_changes_nothing()
    {
        var orchestrator = InForeground();
        var step = Press(orchestrator, ActionKind.Back);
        var back = Assert.Single(step.Commands.OfType<NavigateBack>());
        var timer = Assert.Single(step.Commands.OfType<ScheduleTimer>());

        _time.Advance(TimeSpan.FromMilliseconds(500));
        AssertWentHome(orchestrator.Handle(new TimerElapsed(timer.TimerId)));
        var late = orchestrator.Handle(new PageBackAnswered(SiteId, back.CmdId, Handled: true));

        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
    }

    [Fact]
    public void A_ready_session_in_the_background_gets_no_pause()
    {
        var orchestrator = InForeground();
        Press(orchestrator, ActionKind.Home);

        var ready = orchestrator.Handle(new PageSessionReady(SiteId));

        Assert.Empty(ready.Commands);
    }

    [Fact]
    public void A_close_stops_the_browser_without_a_message_to_the_page()
    {
        var orchestrator = InForeground();
        Press(orchestrator, ActionKind.Home);

        var close = orchestrator.Handle(new CloseApp(SiteId));

        Assert.Equal(SiteId, Assert.Single(close.Commands.OfType<StopApp>()).AppId);
        Assert.DoesNotContain(close.Commands, c => c is SendPagePrepareClose or SendPagePause);
    }
}
