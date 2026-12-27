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

    // Ticket 2.8 (AD-31): a website tile with a window that its page opened.
    private const long Popup = 0x3C4D;

    private static AppWindowAttached Windows(long hwnd, params long[] others) =>
        new(SiteId, hwnd, 4321, Adopted: false, OtherHwnds: others.Length == 0 ? null : others);

    private static long[] Minimized(OrchestratorResult step) => step.Commands.OfType<MinimizeWindow>().Select(c => c.Hwnd).ToArray();

    /// <summary>The commands of a step without the publication of the managed windows.</summary>
    private static Command[] WindowCommands(OrchestratorResult step) => step.Commands.Where(c => c is not SetManagedWindows).ToArray();

    // E02-REQ-07: the host closes the keyboard of the old window before the switch, and the field of the new one types into it.
    [Fact]
    public void A_new_window_in_the_foreground_is_activated_and_its_field_types_into_it()
    {
        var orchestrator = InForeground();
        AssertOpened(orchestrator.Handle(Focus()));

        AssertClosed(orchestrator.Handle(Focus(active: false)));
        var switched = orchestrator.Handle(Windows(Popup, Hwnd));
        var opened = orchestrator.Handle(Focus());

        Assert.Equal(Popup, Assert.IsType<ActivateWindow>(Assert.Single(WindowCommands(switched))).Hwnd);
        Assert.Null(switched.Snapshot);
        Assert.Equal(OskTarget.Foreground(Popup), AssertOpened(opened).Target);
        var closed = orchestrator.Handle(Windows(Hwnd));
        Assert.Equal(Hwnd, Assert.Single(closed.Commands.OfType<ActivateWindow>()).Hwnd);
    }

    // E02-REQ-08: one mute of the tree and one minimize for each window, the current one last; a window that is gone changes nothing.
    [Fact]
    public void Home_with_two_windows_mutes_once_and_minimizes_each_and_the_return_activates_the_current_one()
    {
        var orchestrator = InForeground();
        orchestrator.Handle(Windows(Popup, Hwnd));

        var home = Press(orchestrator, ActionKind.Home);

        AssertWentHome(home);
        Assert.Single(home.Commands.OfType<MuteProcessTree>());
        Assert.Equal([Hwnd, Popup], Minimized(home));
        var gone = orchestrator.Handle(new CommandFailed(home.Commands.OfType<MinimizeWindow>().Last().CmdId, ErrorCode.WindowNotFound));
        Assert.Empty(gone.Commands);
        Assert.Null(gone.Snapshot);

        var returned = orchestrator.Handle(new LaunchApp(SiteId));
        Assert.Equal(Popup, Assert.Single(returned.Commands.OfType<ActivateWindow>()).Hwnd);
        Assert.Single(Press(orchestrator, ActionKind.Back).Commands.OfType<NavigateBack>());
        var closed = orchestrator.Handle(Windows(Hwnd));
        Assert.Equal(Hwnd, Assert.Single(closed.Commands.OfType<ActivateWindow>()).Hwnd);
    }

    // E02-REQ-08: a window that the page opens while the tile is in the background stays behind the shell.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_window_that_opens_in_the_background_is_only_minimized(bool anotherApp)
    {
        var orchestrator = InForeground();
        Press(orchestrator, ActionKind.Home);
        if (anotherApp)
        {
            Foreground(orchestrator, "netflix", 0x9999);
        }

        var opened = orchestrator.Handle(Windows(Popup, Hwnd));

        Assert.Equal([Popup], Minimized(opened));
        Assert.Equal(anotherApp ? 0 : 1, opened.Commands.OfType<ShowShell>().Count());
        Assert.Equal(anotherApp ? 1 : 2, WindowCommands(opened).Length);
        Assert.Null(opened.Snapshot);
        Assert.Empty(WindowCommands(orchestrator.Handle(Windows(Popup, Hwnd))));
        Assert.Empty(WindowCommands(orchestrator.Handle(Windows(Hwnd))));
    }

    private static void CompleteWindows(CoreOrchestrator orchestrator, OrchestratorResult step)
    {
        foreach (var window in step.Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }
    }

    /// <summary>A window of the tile comes on top and the observation settles.</summary>
    private static OrchestratorResult Settle(CoreOrchestrator orchestrator, long hwnd)
    {
        var observed = orchestrator.Handle(new ForegroundChanged(hwnd, 4321));
        return orchestrator.Handle(new TimerElapsed(Assert.Single(observed.Commands.OfType<ScheduleTimer>(), timer => timer.Owner == "foreground").TimerId));
    }

    // E02-REQ-08: the new window takes the foreground, and that settles before the host reports the window. The tile stays in the background.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_window_that_takes_the_foreground_in_the_background_does_not_bring_the_tile_back(bool anotherApp)
    {
        var orchestrator = InForeground();
        CompleteWindows(orchestrator, Press(orchestrator, ActionKind.Home));
        if (anotherApp)
        {
            orchestrator.Handle(new LaunchApp("netflix"));
            CompleteWindows(orchestrator, orchestrator.Handle(new AppWindowAttached("netflix", 0x9999, 5555, Adopted: false)));
        }

        var settled = Settle(orchestrator, Popup);
        var opened = orchestrator.Handle(Windows(Popup, Hwnd));

        Assert.Null(settled.ForegroundSwitch);
        Assert.Empty(settled.Commands);
        Assert.Equal([Popup], Minimized(opened));
        Assert.Equal(anotherApp ? 0 : 1, opened.Commands.OfType<ShowShell>().Count());
        Assert.Empty(opened.Commands.OfType<ActivateWindow>());
    }

    // AD-15: a window that the tile already has is still a switch from outside (Alt+Tab).
    [Theory]
    [InlineData(Hwnd)]
    [InlineData(Popup)]
    public void A_known_window_of_a_background_tile_on_top_brings_the_tile_back(long hwnd)
    {
        var orchestrator = InForeground();
        orchestrator.Handle(Windows(Popup, Hwnd));
        CompleteWindows(orchestrator, Press(orchestrator, ActionKind.Home));

        Assert.Equal(SiteId, Settle(orchestrator, hwnd).ForegroundSwitch!.AppId);
    }

    // E02-REQ-08: the adoption of a tile with two windows.
    [Fact]
    public void An_adopted_website_with_two_windows_mutes_once_and_minimizes_each()
    {
        var orchestrator = Start();

        var adopted = orchestrator.Handle(new AppWindowAttached(SiteId, Popup, 4321, Adopted: true, OtherHwnds: [Hwnd]));

        AssertWentHome(adopted);
        Assert.Single(adopted.Commands.OfType<MuteProcessTree>());
        Assert.Equal([Hwnd, Popup], Minimized(adopted));
        Assert.Single(adopted.Commands.OfType<ShowShell>());
    }

    [Fact]
    public void A_failure_of_a_website_with_two_windows_minimizes_each()
    {
        var orchestrator = InForeground();
        orchestrator.Handle(Windows(Popup, Hwnd));

        var failed = orchestrator.Handle(new CdpLost(SiteId));

        Assert.Equal(AppLifecycleState.Failed, StateOf(failed.Snapshot!, SiteId));
        Assert.Equal([Hwnd, Popup], Minimized(failed));
        Assert.Single(failed.Commands.OfType<MuteProcessTree>());
    }

    // E02-REQ-08: Home from the shell puts every window of a background tile down again.
    [Fact]
    public void A_second_Home_from_the_shell_minimizes_each_window_again()
    {
        var orchestrator = InForeground();
        orchestrator.Handle(Windows(Popup, Hwnd));
        Press(orchestrator, ActionKind.Home);

        Assert.Equal([Hwnd, Popup], Minimized(Press(orchestrator, ActionKind.Home)));
    }

    // E02-REQ-08: a resume from standby with two windows.
    [Fact]
    public void A_resume_with_two_windows_mutes_once_and_minimizes_each()
    {
        var orchestrator = InForeground();
        orchestrator.Handle(Windows(Popup, Hwnd));

        var resumed = orchestrator.Handle(new SystemResumed("powerModes"));

        Assert.Single(resumed.Commands.OfType<MuteProcessTree>());
        Assert.Equal([Hwnd, Popup], Minimized(resumed));
        Assert.Single(resumed.Commands.OfType<ShowShell>());
    }

    // A close forgets the windows: the next start of the tile has one window again.
    [Fact]
    public void A_close_with_two_windows_stops_the_tile_and_forgets_the_windows()
    {
        var orchestrator = InForeground();
        orchestrator.Handle(Windows(Popup, Hwnd));
        Press(orchestrator, ActionKind.Home);

        var close = orchestrator.Handle(new CloseApp(SiteId));
        orchestrator.Handle(new ProcessExited(SiteId));
        orchestrator.Handle(new CommandCompleted(Assert.Single(close.Commands.OfType<StopApp>()).CmdId));
        Foreground(orchestrator, SiteId, Hwnd);

        Assert.Equal([Hwnd], Minimized(Press(orchestrator, ActionKind.Home)));
    }

    // AD-15: a change of window of another type stays without a window command.
    [Theory]
    [InlineData("netflix")]
    [InlineData("moonlight-pc")]
    public void A_change_of_window_of_another_type_gives_no_window_command(string appId)
    {
        var orchestrator = new CoreOrchestrator(WebAndMoonlight(), _time);
        orchestrator.Handle(new OrchestratorStarted());
        Foreground(orchestrator, appId, Hwnd);

        var changed = orchestrator.Handle(new AppWindowAttached(appId, Popup, 4321, Adopted: false));

        Assert.Empty(WindowCommands(changed));
        Assert.Null(changed.Snapshot);
    }
}
