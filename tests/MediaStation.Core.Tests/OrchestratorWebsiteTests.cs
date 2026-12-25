using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>
/// Tickets 2.1 and 2.3: an own website tile in the Orchestrator (AD-26, AD-31): the path of a native app with a Back in its browser,
/// with the keyboard of a text field of its page (AD-7, AD-8, AD-9).
/// </summary>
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

    private static PageTextFocusReported Focus(bool active = true) => new(SiteId, active);

    private static ShowOsk AssertOpened(OrchestratorResult result)
    {
        var show = Assert.Single(result.Commands.OfType<ShowOsk>());
        Assert.Equal(InputMode.Osk, Assert.Single(result.Commands.OfType<SetInputRouting>()).Mode);
        Assert.Empty(result.Commands.OfType<SendPageOsk>());
        return show;
    }

    private static void AssertClosed(OrchestratorResult result)
    {
        Assert.Single(result.Commands.OfType<HideOsk>());
        Assert.Equal(InputMode.App, Assert.Single(result.Commands.OfType<SetInputRouting>()).Mode);
        Assert.Empty(result.Commands.OfType<SendPageOsk>());
        Assert.Equal(OskReasons.TextFocusLost, result.Osk!.Reason);
    }

    [Fact]
    public void A_text_field_opens_the_keyboard_that_types_into_the_window_and_its_end_closes_it()
    {
        var orchestrator = InForeground();

        var opened = orchestrator.Handle(Focus());
        var closed = orchestrator.Handle(Focus(active: false));

        Assert.Equal(OskTarget.Foreground(Hwnd), AssertOpened(opened).Target);
        AssertClosed(closed);
    }

    [Fact]
    public void Without_a_window_a_text_field_opens_a_keyboard_without_a_target()
    {
        var orchestrator = Start();
        Foreground(orchestrator, SiteId, 0);

        var opened = orchestrator.Handle(Focus());

        Assert.Equal(OskTarget.None, AssertOpened(opened).Target);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Keyboard_button_types_into_the_window_with_and_without_a_field(bool field)
    {
        var orchestrator = InForeground();
        if (field)
        {
            orchestrator.Handle(Focus());
            Press(orchestrator, ActionKind.Keyboard);
        }

        var opened = Press(orchestrator, ActionKind.Keyboard);

        Assert.Equal(OskTarget.Foreground(Hwnd), AssertOpened(opened).Target);
    }

    [Fact]
    public void A_field_that_loses_focus_closes_the_keyboard_of_the_button()
    {
        var orchestrator = InForeground();
        Press(orchestrator, ActionKind.Keyboard);

        AssertClosed(orchestrator.Handle(Focus(active: false)));
    }

    [Fact]
    public void A_field_after_a_keyboard_without_a_target_gives_it_the_window()
    {
        var orchestrator = Start();
        Foreground(orchestrator, SiteId, 0);
        var shown = AssertOpened(Press(orchestrator, ActionKind.Keyboard));
        Assert.Equal(OskTarget.None, shown.Target);
        orchestrator.Handle(new AppWindowAttached(SiteId, Hwnd, 4321, Adopted: false));

        var result = orchestrator.Handle(Focus());

        var target = Assert.IsType<SetOskTarget>(Assert.Single(result.Commands));
        Assert.Equal((shown.ShowId, OskTarget.Foreground(Hwnd)), (target.ShowId, target.Target));
    }

    // The script tells each field that gets the focus: the keyboard that the user closed over one field opens for the next one.
    [Fact]
    public void The_next_field_opens_the_keyboard_again_after_the_user_closed_it_and_changes_nothing_while_it_is_open()
    {
        var orchestrator = InForeground();
        AssertOpened(orchestrator.Handle(Focus()));

        Assert.Empty(orchestrator.Handle(Focus()).Commands);
        Press(orchestrator, ActionKind.Keyboard);

        Assert.Equal(OskTarget.Foreground(Hwnd), AssertOpened(orchestrator.Handle(Focus())).Target);
    }

    // `SetOskTarget` removes the hint of the panel, so it must not go without a window to type into.
    [Fact]
    public void Without_a_window_a_field_does_not_change_an_open_keyboard_without_a_target()
    {
        var orchestrator = Start();
        Foreground(orchestrator, SiteId, 0);
        AssertOpened(Press(orchestrator, ActionKind.Keyboard));

        var result = orchestrator.Handle(Focus());

        Assert.Empty(result.Commands);
        Assert.True(orchestrator.HasTextFocus(SiteId));
    }

    [Fact]
    public void A_field_of_a_website_in_the_background_is_only_remembered()
    {
        var orchestrator = InForeground();
        Press(orchestrator, ActionKind.Home);

        var reported = orchestrator.Handle(Focus());
        var back = orchestrator.Handle(new LaunchApp(SiteId));

        Assert.Empty(reported.Commands);
        Assert.True(orchestrator.HasTextFocus(SiteId));
        Assert.Equal(AppLifecycleState.Foreground, StateOf(back.Snapshot!, SiteId));
        Assert.DoesNotContain(back.Commands, c => c is ShowOsk);
    }

    [Fact]
    public void An_adopted_website_goes_to_the_background_muted_and_minimized()
    {
        var orchestrator = Start();

        var adopted = orchestrator.Handle(new AppWindowAttached(SiteId, Hwnd, 4321, Adopted: true));

        AssertWentHome(adopted);
    }
}
