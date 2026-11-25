using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.8 (AD-7, AD-8 "Siatka wyjść" and "Utrata pola", AD-9, AD-14; DW-112, DW-227): the keyboard closes at every exit with <c>HideOsk</c> first and
/// <c>SendPageOsk{active:false}</c> right after it, before window commands and <c>SendPagePause</c>; a lost text field of the target app closes it; a new
/// document of the app gets <c>osk{active:true}</c> again while it stays open.
/// </summary>
public class OrchestratorOskClosingTests
{
    private const long ShellHwnd = 0x500;
    private const long NetflixHwnd = 0x1A2B;
    private const int NetflixPid = 4321;
    private const long PlexHwnd = 0x3C4D;
    private const int PlexPid = 777;
    private const long ForeignHwnd = 0x9999;
    private const string Netflix = "netflix";
    private const string Plex = "plex";

    private sealed class FakeLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorOskClosingTests.ShellHwnd;

        public long OskHwnd => 0x7777;
    }

    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press) => new(kind, phase, ActionSource.Remote, 5);

    private static PageTextFocusReported Focus(bool active = true, string appId = Netflix) => new(appId, active);

    private static CoreOrchestrator WebWithOsk()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        var opened = orchestrator.Handle(Focus());
        Assert.Equal(OskTraceKind.Opened, opened.Osk!.Kind);
        return orchestrator;
    }

    private static void CompleteWindowCommands(CoreOrchestrator orchestrator, OrchestratorResult result)
    {
        foreach (var window in result.Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }
    }

    /// <summary>An orchestrator with a lookup that knows the shell, Netflix launched by the product and its keyboard open.</summary>
    private static CoreOrchestrator LaunchedWebWithOsk()
    {
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new LaunchApp(Netflix));
        CompleteWindowCommands(orchestrator, orchestrator.Handle(new AppWindowAttached(Netflix, NetflixHwnd, NetflixPid, Adopted: false)));
        orchestrator.Handle(Focus());
        return orchestrator;
    }

    private static OrchestratorResult Settle(CoreOrchestrator orchestrator, long hwnd, int pid)
    {
        var observed = orchestrator.Handle(new ForegroundChanged(hwnd, pid));
        var timer = Assert.Single(observed.Commands.OfType<ScheduleTimer>(), scheduled => scheduled.Owner == "foreground");
        return orchestrator.Handle(new TimerElapsed(timer.TimerId));
    }

    private static int IndexOf<T>(OrchestratorResult result) where T : Command =>
        result.Commands.ToList().FindIndex(command => command is T);

    /// <summary>The order AD-8 fixes for every step that closes the keyboard: <c>HideOsk</c>, then (a page that is alive) <c>SendPageOsk{false}</c>, then the rest.</summary>
    private static void AssertHideFirst(OrchestratorResult result, bool pageAlive)
    {
        Assert.IsType<HideOsk>(result.Commands[0]);
        Assert.Single(result.Commands.OfType<HideOsk>());
        if (pageAlive)
        {
            var page = Assert.IsType<SendPageOsk>(result.Commands[1]);
            Assert.False(page.Active);
            Assert.Equal(Netflix, page.AppId);
        }
        else
        {
            Assert.Empty(result.Commands.OfType<SendPageOsk>());
        }

        var hide = result.Commands.ToList().FindIndex(command => command is HideOsk);
        for (var i = 0; i < result.Commands.Count; i++)
        {
            if (result.Commands[i] is WindowCommand or SendPagePause or MuteProcessTree or UnmuteProcessTree or SetInputRouting)
            {
                Assert.True(i > hide, $"{result.Commands[i].GetType().Name} at {i} is not after HideOsk at {hide}");
                if (pageAlive)
                {
                    Assert.True(i > 1, $"{result.Commands[i].GetType().Name} at {i} is not after SendPageOsk");
                }
            }
        }
    }

    // ── textFocus{active:false}: DW-227 ──────────────────────────────────────

    [Fact]
    public void Lost_text_field_of_the_target_app_closes_the_keyboard_like_done_and_routes_back_to_the_app()
    {
        var orchestrator = WebWithOsk();

        var result = orchestrator.Handle(Focus(active: false));

        var hide = Assert.IsType<HideOsk>(result.Commands[0]);
        Assert.Equal(1, hide.ShowId);
        Assert.Equal(new SendPageOsk(hide.CmdId + 1, Netflix, Active: false, AdoptionPending: false), result.Commands[1]);
        var routing = Assert.IsType<SetInputRouting>(result.Commands[2]);
        Assert.Equal(InputMode.App, routing.Mode);
        Assert.Equal(AppType.Web, routing.AppType);
        Assert.Equal(PointerPolicy.Blocked, routing.Pointer);
        Assert.Null(routing.ClipHwnd);
        Assert.Equal(3, result.Commands.Count);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.TextFocusLost), result.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, false, Ignored: false), result.TextFocus);
    }

    [Fact]
    public void The_text_focus_lost_reason_constant_equals_the_logged_string()
    {
        Assert.Equal("textFocusLost", OskReasons.TextFocusLost);
    }

    [Fact]
    public void After_a_lost_text_field_the_keyboard_is_closed_for_good_and_the_fact_is_forgotten()
    {
        var orchestrator = WebWithOsk();
        orchestrator.Handle(Focus(active: false));

        var late = orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Back));
        var navigation = orchestrator.Handle(Act(ActionKind.Up));
        var keyboard = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(OskReasons.StaleShowId, late.Osk!.Reason);
        Assert.IsType<SendPageAction>(Assert.Single(navigation.Commands));

        // The fact is forgotten, so the button opens the keyboard without a field (ticket 8.25), with a show of its own.
        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(keyboard.Commands[0]).Target);
        Assert.Equal(2, ((ShowOsk)keyboard.Commands[0]).ShowId);
        Assert.Equal(false, keyboard.Osk!.Field);
    }

    [Fact]
    public void A_new_field_after_a_lost_one_opens_a_new_show()
    {
        var orchestrator = WebWithOsk();
        orchestrator.Handle(Focus(active: false));

        var reopened = orchestrator.Handle(Focus());

        Assert.Equal(2, Assert.IsType<ShowOsk>(reopened.Commands[0]).ShowId);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 2, Netflix, OskReasons.TextFocus) { Field = true }, reopened.Osk);
    }

    [Fact]
    public void A_lost_field_with_the_keyboard_closed_does_nothing_and_leaves_no_trace()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(Focus());
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var result = orchestrator.Handle(Focus(active: false));

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
        Assert.Null(result.Snapshot);
        Assert.Equal(new TextFocusHandled(Netflix, false, Ignored: false), result.TextFocus);
    }

    [Fact]
    public void A_lost_field_of_another_app_leaves_the_keyboard_over_the_target_app_open()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(Focus());

        var result = orchestrator.Handle(Focus(active: false, appId: Plex));

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
        Assert.True(result.TextFocus!.Ignored);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands));
    }

    [Fact]
    public void A_field_that_appears_while_the_keyboard_is_open_closes_nothing()
    {
        var orchestrator = WebWithOsk();

        var result = orchestrator.Handle(Focus(active: true));

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
    }

    [Fact]
    public void A_lost_field_over_a_foreground_target_never_arrives_from_a_page_and_closes_nothing()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, PlexHwnd);
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var result = orchestrator.Handle(Focus(active: false, appId: Plex));

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands));
    }

    [Fact]
    public void A_reload_without_a_lost_field_leaves_the_keyboard_open_until_back_or_done()
    {
        var orchestrator = WebWithOsk();

        // The new document starts without a field and no `false` comes: the memory of the fact is cleared, the keyboard is not touched.
        var ready = orchestrator.Handle(new PageSessionReady(Netflix));

        Assert.Empty(ready.Commands.OfType<HideOsk>());
        Assert.Null(ready.Osk);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Right)).Commands));
        var closed = orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Done));
        Assert.Equal(OskReasons.Done, closed.Osk!.Reason);
    }

    // ── osk{active:true} after PageSessionReady: DW-112, part two ─────────────

    [Fact]
    public void A_new_document_over_the_open_keyboard_gets_osk_active_again_and_the_keyboard_stays_open()
    {
        var orchestrator = WebWithOsk();

        var ready = orchestrator.Handle(new PageSessionReady(Netflix));

        var page = Assert.IsType<SendPageOsk>(Assert.Single(ready.Commands));
        Assert.Equal(new SendPageOsk(page.CmdId, Netflix, Active: true, AdoptionPending: false), page);
        Assert.Null(ready.Osk);
        Assert.Null(ready.Snapshot);
        Assert.Empty(ready.Actions);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Right)).Commands));
        Assert.Equal(OskTraceKind.Closed, orchestrator.Handle(Act(ActionKind.Keyboard)).Osk!.Kind);
    }

    [Fact]
    public void Every_new_document_over_the_open_keyboard_tells_the_page_again()
    {
        var orchestrator = WebWithOsk();

        var first = Assert.Single(orchestrator.Handle(new PageSessionReady(Netflix)).Commands.OfType<SendPageOsk>());
        var second = Assert.Single(orchestrator.Handle(new PageSessionReady(Netflix)).Commands.OfType<SendPageOsk>());

        Assert.True(second.CmdId > first.CmdId);
        Assert.True(first.Active);
        Assert.True(second.Active);
    }

    [Fact]
    public void A_ready_session_with_the_keyboard_closed_tells_the_page_nothing()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(Focus());
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var ready = orchestrator.Handle(new PageSessionReady(Netflix));

        Assert.Empty(ready.Commands);
    }

    [Fact]
    public void A_ready_session_of_an_app_in_background_gets_only_the_pause_and_no_osk()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, Netflix);

        var ready = orchestrator.Handle(new PageSessionReady(Netflix));

        Assert.IsType<SendPagePause>(Assert.Single(ready.Commands));
    }

    [Fact]
    public void A_ready_session_of_another_app_does_not_touch_the_keyboard_over_this_one()
    {
        var orchestrator = WebWithOsk();

        var ready = orchestrator.Handle(new PageSessionReady(Plex));

        Assert.Empty(ready.Commands);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Right)).Commands));
    }

    [Fact]
    public void The_new_document_after_an_adoption_gets_osk_with_the_adoption_flag_lifted()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new AppWindowAttached(Netflix, NetflixHwnd, NetflixPid, Adopted: true));
        var launch = orchestrator.Handle(new LaunchApp(Netflix));
        CompleteWindowCommands(orchestrator, launch);
        var opened = orchestrator.Handle(Focus());
        Assert.True(opened.Commands.OfType<SendPageOsk>().Single().AdoptionPending);

        var ready = orchestrator.Handle(new PageSessionReady(Netflix));

        var page = Assert.Single(ready.Commands.OfType<SendPageOsk>());
        Assert.True(page.Active);
        Assert.False(page.AdoptionPending);
    }

    // ── Every closing starts with HideOsk and SendPageOsk{false} ─────────────

    [Fact]
    public void Home_closes_with_hide_osk_then_page_osk_before_the_pause_and_the_window_commands()
    {
        var orchestrator = WebWithOsk();

        var home = orchestrator.Handle(Act(ActionKind.Home));

        AssertHideFirst(home, pageAlive: true);
        Assert.True(IndexOf<SendPagePause>(home) > 1);
        Assert.True(IndexOf<ShowShell>(home) > 1);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Exit) with { Action = OskCloseAction.Home }, home.Osk);
    }

    [Fact]
    public void Home_over_the_keyboard_of_a_native_app_hides_first_and_sends_no_page_message()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, PlexHwnd);
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var home = orchestrator.Handle(Act(ActionKind.Home));

        Assert.IsType<HideOsk>(home.Commands[0]);
        Assert.Empty(home.Commands.OfType<SendPageOsk>());
        Assert.True(IndexOf<MuteProcessTree>(home) > 0);
        Assert.True(IndexOf<ShowShell>(home) > 0);
    }

    [Fact]
    public void Switch_from_outside_to_the_shell_closes_with_hide_osk_and_page_osk_first()
    {
        var orchestrator = LaunchedWebWithOsk();

        var settled = Settle(orchestrator, ShellHwnd, 10);

        Assert.Equal(ForegroundOwner.Shell, settled.ForegroundSwitch!.Owner);
        AssertHideFirst(settled, pageAlive: true);
        Assert.True(IndexOf<SendPagePause>(settled) > 1);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Exit), settled.Osk);
    }

    [Fact]
    public void Switch_from_outside_to_another_managed_app_closes_with_hide_osk_and_page_osk_before_the_leave()
    {
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new LaunchApp(Plex));
        CompleteWindowCommands(orchestrator, orchestrator.Handle(new AppWindowAttached(Plex, PlexHwnd, PlexPid, Adopted: false)));
        CompleteWindowCommands(orchestrator, orchestrator.Handle(Act(ActionKind.Home)));
        orchestrator.Handle(new LaunchApp(Netflix));
        CompleteWindowCommands(orchestrator, orchestrator.Handle(new AppWindowAttached(Netflix, NetflixHwnd, NetflixPid, Adopted: false)));
        orchestrator.Handle(Focus());

        var settled = Settle(orchestrator, PlexHwnd, PlexPid);

        Assert.Equal(new ForegroundSwitch(ForegroundOwner.App, Plex, settled.ForegroundSwitch!.TransitionId), settled.ForegroundSwitch);
        AssertHideFirst(settled, pageAlive: true);
        Assert.True(IndexOf<SendPagePause>(settled) > 1);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Exit), settled.Osk);
    }

    [Fact]
    public void A_foreign_window_on_top_changes_nothing_and_the_keyboard_stays_open()
    {
        var orchestrator = LaunchedWebWithOsk();

        var settled = Settle(orchestrator, ForeignHwnd, 5);

        Assert.Empty(settled.Commands);
        Assert.Null(settled.ForegroundSwitch);
        Assert.Null(settled.Osk);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Right)).Commands));
    }

    [Theory]
    [InlineData("cdpLost", false)]
    [InlineData("processExited", false)]
    [InlineData("versionRejected", false)]
    [InlineData("resumed", true)]
    public void Every_exit_orders_hide_osk_then_page_osk_before_everything_else(string exit, bool pageAlive)
    {
        var orchestrator = WebWithOsk();

        var result = exit switch
        {
            "cdpLost" => orchestrator.Handle(new CdpLost(Netflix)),
            "processExited" => orchestrator.Handle(new ProcessExited(Netflix)),
            "versionRejected" => orchestrator.Handle(new PageVersionRejected(Netflix, 2)),
            _ => orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC")),
        };

        AssertHideFirst(result, pageAlive);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Exit), result.Osk);
    }

    [Fact]
    public void A_failure_of_the_app_closes_the_keyboard_first_and_the_app_is_failed()
    {
        var orchestrator = WebWithOsk();

        var lost = orchestrator.Handle(new CdpLost(Netflix));

        Assert.Equal(AppLifecycleState.Failed, StateOf(lost.Snapshot!, Netflix));
        AssertHideFirst(lost, pageAlive: false);
    }

    [Fact]
    public void Closing_the_target_app_while_the_keyboard_is_open_is_ignored_and_the_keyboard_stays_open()
    {
        var orchestrator = WebWithOsk();

        // `CloseApp` and `RestartApp` take only an app in Background or Failed: the app of the open keyboard is in Foreground, so nothing happens.
        var close = orchestrator.Handle(new CloseApp(Netflix));
        var restart = orchestrator.Handle(new RestartApp(Netflix));

        Assert.Empty(close.Commands);
        Assert.Empty(restart.Commands);
        Assert.Null(close.Osk);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Right)).Commands));
    }
}
