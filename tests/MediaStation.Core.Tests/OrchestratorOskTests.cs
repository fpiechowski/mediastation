using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.3 (AD-8, AD-9): the Orchestrator opens and closes the on-screen keyboard without a window: <c>ShowOsk</c>, <c>HideOsk</c>, the <c>osk</c> mode,
/// the <c>Keyboard</c> gate of the AD-8 table, Actions of the mode going only to <c>IOskPort</c> and the exits that close the keyboard.
/// </summary>
public class OrchestratorOskTests
{
    private const long ShellHwnd = 0x500;
    private const string Netflix = "netflix";
    private const string Plex = "plex";
    private const string Moonlight = "moonlight-pc";

    private sealed class FakeLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorOskTests.ShellHwnd;

        public long OskHwnd { get; set; }
    }

    /// <summary>A lookup written before the keyboard existed: it implements only <see cref="IForegroundLookup.ShellHwnd"/>, so <c>OskHwnd</c> is the default member.</summary>
    private sealed class ShellOnlyLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorOskTests.ShellHwnd;
    }

    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press) => new(kind, phase, ActionSource.Remote, 5);

    private static PageTextFocusReported Focus(bool active = true, string appId = Netflix) => new(appId, active);

    /// <summary>Netflix in <c>Foreground</c> with the fact reported and the keyboard it opened closed again: the <c>app</c> mode, <c>Keyboard</c> opens the next show.</summary>
    private static CoreOrchestrator WebWithFocus(IForegroundLookup? lookup = null)
    {
        var orchestrator = lookup is null ? Started().Orchestrator : StartedLooking(lookup);
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(Focus());
        orchestrator.Handle(Act(ActionKind.Keyboard));
        return orchestrator;
    }

    /// <summary>Netflix with the keyboard open (show 1), opened by <c>textFocus</c>.</summary>
    private static CoreOrchestrator WebWithOsk()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        var opened = orchestrator.Handle(Focus());
        Assert.Equal(OskTraceKind.Opened, opened.Osk!.Kind);
        return orchestrator;
    }

    private static CoreOrchestrator StartedLooking(IForegroundLookup lookup)
    {
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), lookup);
        orchestrator.Handle(new OrchestratorStarted());
        return orchestrator;
    }

    private static CoreOrchestrator NativeWithOsk(long hwnd = 0x3C4D)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, hwnd);
        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));
        Assert.Equal(OskTraceKind.Opened, opened.Osk!.Kind);
        return orchestrator;
    }

    private static void AssertRouting(Command command, InputMode mode, AppType? appType, PointerPolicy pointer)
    {
        var routing = Assert.IsType<SetInputRouting>(command);
        Assert.Equal(mode, routing.Mode);
        Assert.Equal(appType, routing.AppType);
        Assert.Equal(pointer, routing.Pointer);
        Assert.Null(routing.ClipHwnd);
    }

    private static void AssertNothing(OrchestratorResult result)
    {
        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
    }

    // ── Keyboard: the AD-8 table ─────────────────────────────────────────────

    [Fact]
    public void Keyboard_over_web_app_with_text_focus_shows_the_keyboard_and_routes_osk()
    {
        var orchestrator = WebWithFocus();

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        var show = Assert.IsType<ShowOsk>(result.Commands[0]);
        Assert.Equal(OskTarget.Web(Netflix), show.Target);
        Assert.Equal(2, show.ShowId);
        Assert.Equal([typeof(ShowOsk), typeof(SendPageOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        Assert.Equal(new SendPageOsk(show.CmdId + 1, Netflix, Active: true, AdoptionPending: false), result.Commands[1]);
        AssertRouting(result.Commands[2], InputMode.Osk, AppType.Web, PointerPolicy.Allowed);
        Assert.True(result.Commands[2].CmdId > result.Commands[1].CmdId);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 2, Netflix, OskReasons.Keyboard) { Field = true }, result.Osk);
    }

    [Fact]
    public void Keyboard_over_web_app_without_text_focus_shows_the_keyboard_without_a_target()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        var show = Assert.IsType<ShowOsk>(result.Commands[0]);
        Assert.Equal(OskTarget.None, show.Target);
        Assert.Equal([typeof(ShowOsk), typeof(SendPageOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        Assert.Equal(new SendPageOsk(show.CmdId + 1, Netflix, Active: true, AdoptionPending: false), result.Commands[1]);
        AssertRouting(result.Commands[2], InputMode.Osk, AppType.Web, PointerPolicy.Allowed);
        Assert.Null(result.Snapshot);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Netflix, OskReasons.Keyboard) { Field = false }, result.Osk);
    }

    [Fact]
    public void Keyboard_after_the_text_focus_ended_shows_the_keyboard_without_a_target()
    {
        var orchestrator = WebWithFocus();
        orchestrator.Handle(Act(ActionKind.Keyboard));
        orchestrator.Handle(Focus(active: false));

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        Assert.Equal(false, result.Osk!.Field);
    }

    [Fact]
    public void Keyboard_over_native_app_shows_the_keyboard_over_its_window()
    {
        const long hwnd = 0x3C4D;
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, hwnd);

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        var show = Assert.IsType<ShowOsk>(result.Commands[0]);
        Assert.Equal(OskTarget.Foreground(hwnd), show.Target);
        Assert.Equal(1, show.ShowId);
        AssertRouting(result.Commands[1], InputMode.Osk, AppType.Native, PointerPolicy.Allowed);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Plex, OskReasons.Keyboard) { Field = true }, result.Osk);
    }

    [Fact]
    public void Keyboard_over_moonlight_app_shows_the_keyboard_over_its_window()
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        Foreground(orchestrator, Moonlight, 0x4D5E);

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(OskTarget.Foreground(0x4D5E), Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        AssertRouting(result.Commands[1], InputMode.Osk, AppType.Moonlight, PointerPolicy.Allowed);
    }

    /// <summary>Ticket 10.10: the whole round trip of the Keyboard button over an app started from a tile, as the `verify` of the ticket reads it.</summary>
    [Theory]
    [InlineData(Plex, AppType.Native, 0x3C4D)]
    [InlineData(Moonlight, AppType.Moonlight, 0x4D5E)]
    public void Keyboard_opens_and_closes_the_keyboard_over_a_native_or_moonlight_window_and_nothing_follows_the_hide(string appId, AppType appType, long hwnd)
    {
        var (orchestrator, _) = appType == AppType.Moonlight ? StartedWith(WebAndMoonlight()) : Started();
        Foreground(orchestrator, appId, hwnd);

        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));

        var show = Assert.IsType<ShowOsk>(opened.Commands[0]);
        Assert.Equal(OskTarget.Foreground(hwnd), show.Target);
        AssertRouting(opened.Commands[1], InputMode.Osk, appType, PointerPolicy.Allowed);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, show.ShowId, appId, OskReasons.Keyboard) { Field = true }, opened.Osk);

        var closed = orchestrator.Handle(Act(ActionKind.Keyboard));

        var hide = Assert.IsType<HideOsk>(closed.Commands[0]);
        Assert.Equal(show.ShowId, hide.ShowId);
        AssertRouting(closed.Commands[1], InputMode.App, appType, PointerPolicy.Allowed);
        Assert.Equal(2, closed.Commands.Count);
        Assert.Equal(OskTraceKind.Closed, closed.Osk!.Kind);

        foreach (var kind in new[] { ActionKind.Ok, ActionKind.Down })
        {
            var after = orchestrator.Handle(Act(kind));
            Assert.DoesNotContain(after.Commands, command => command is SendOskAction);
            Assert.Null(after.Osk);
        }
    }

    [Theory]
    [InlineData(0)]
    public void Keyboard_over_native_app_without_a_known_window_shows_the_keyboard_without_a_target(long hwnd)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, hwnd);

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        AssertRouting(result.Commands[1], InputMode.Osk, AppType.Native, PointerPolicy.Allowed);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Plex, OskReasons.Keyboard) { Field = false }, result.Osk);
    }

    [Fact]
    public void Keyboard_over_moonlight_app_without_a_known_window_shows_the_keyboard_without_a_target()
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        Foreground(orchestrator, Moonlight, hwnd: 0);

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        AssertRouting(result.Commands[1], InputMode.Osk, AppType.Moonlight, PointerPolicy.Allowed);
        Assert.Equal(false, result.Osk!.Field);
    }

    [Fact]
    public void Keyboard_in_shell_mode_shows_the_keyboard_over_the_home_screen_with_a_snapshot()
    {
        var (orchestrator, _) = Started();

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        var show = Assert.IsType<ShowOsk>(result.Commands[0]);
        Assert.Equal(OskTarget.None, show.Target);
        Assert.Equal(1, show.ShowId);
        Assert.Equal([typeof(ShowOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        AssertRouting(result.Commands[1], InputMode.Osk, null, PointerPolicy.Allowed);
        Assert.True(result.Snapshot!.ShellOsk);
        Assert.Empty(result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, null, OskReasons.Keyboard) { Field = false }, result.Osk);
    }

    [Theory]
    [InlineData(ActionPhase.Repeat)]
    [InlineData(ActionPhase.Long)]
    public void Keyboard_in_other_phases_does_nothing_in_any_mode(ActionPhase phase)
    {
        var shell = Started().Orchestrator;
        var web = WebWithFocus();
        var osk = WebWithOsk();

        foreach (var orchestrator in new[] { shell, web, osk })
        {
            var result = orchestrator.Handle(Act(ActionKind.Keyboard, phase));

            AssertNothing(result);
            Assert.Null(result.Osk);
        }

        // The open keyboard stays open: `Keyboard` `press` still closes this very show.
        Assert.IsType<HideOsk>(osk.Handle(Act(ActionKind.Keyboard)).Commands[0]);
    }

    [Fact]
    public void Keyboard_in_osk_mode_hides_the_keyboard_and_restores_the_routing_of_the_app()
    {
        var orchestrator = WebWithOsk();

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        var hide = Assert.IsType<HideOsk>(result.Commands[0]);
        Assert.Equal(1, hide.ShowId);
        Assert.Equal(new SendPageOsk(hide.CmdId + 1, Netflix, Active: false, AdoptionPending: false), result.Commands[1]);
        AssertRouting(result.Commands[2], InputMode.App, AppType.Web, PointerPolicy.Blocked);
        Assert.Equal(3, result.Commands.Count);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Keyboard) with { Action = OskCloseAction.Keyboard }, result.Osk);
    }

    [Fact]
    public void Routing_back_uses_the_pointer_policy_of_the_app()
    {
        var orchestrator = NativeWithOsk();

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        AssertRouting(result.Commands[1], InputMode.App, AppType.Native, PointerPolicy.Allowed);
    }

    [Fact]
    public void Show_id_grows_with_every_show_and_starts_at_one()
    {
        var orchestrator = WebWithFocus();
        var ids = new List<long>();

        for (var i = 0; i < 3; i++)
        {
            ids.Add(Assert.IsType<ShowOsk>(orchestrator.Handle(Act(ActionKind.Keyboard)).Commands[0]).ShowId);
            orchestrator.Handle(Act(ActionKind.Keyboard));
        }

        // `WebWithFocus` already used show 1 (opened by the fact), so the three shows here are 2, 3 and 4.
        Assert.Equal([2L, 3L, 4L], ids);
    }

    // ── textFocus opens the keyboard ─────────────────────────────────────────

    [Fact]
    public void Text_focus_of_the_active_web_app_opens_the_keyboard_like_keyboard_does()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);

        var result = orchestrator.Handle(Focus());

        Assert.Equal(OskTarget.Web(Netflix), Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        Assert.Equal(new SendPageOsk(result.Commands[0].CmdId + 1, Netflix, Active: true, AdoptionPending: false), result.Commands[1]);
        AssertRouting(result.Commands[2], InputMode.Osk, AppType.Web, PointerPolicy.Allowed);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: false), result.TextFocus);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Netflix, OskReasons.TextFocus) { Field = true }, result.Osk);
    }

    [Fact]
    public void Text_focus_while_the_keyboard_is_open_does_not_show_it_again()
    {
        var orchestrator = WebWithOsk();

        var result = orchestrator.Handle(Focus());

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: false), result.TextFocus);
        Assert.Equal(OskTraceKind.Closed, orchestrator.Handle(Act(ActionKind.Keyboard)).Osk!.Kind);
    }

    [Fact]
    public void Text_focus_of_an_app_outside_foreground_is_remembered_and_does_not_open_the_keyboard()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, Netflix);

        var result = orchestrator.Handle(Focus());

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: false), result.TextFocus);
    }

    [Fact]
    public void Ended_text_focus_does_not_open_the_keyboard()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);

        var result = orchestrator.Handle(Focus(active: false));

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
    }

    [Fact]
    public void Text_focus_of_a_non_web_app_is_ignored_and_opens_nothing()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, 0x3C4D);

        var result = orchestrator.Handle(Focus(appId: Plex));

        Assert.Empty(result.Commands);
        Assert.Null(result.Osk);
        Assert.True(result.TextFocus!.Ignored);
    }

    // ── Actions in the osk mode ──────────────────────────────────────────────

    public static TheoryData<ActionKind, ActionPhase> OskActions => new()
    {
        { ActionKind.Up, ActionPhase.Press },
        { ActionKind.Up, ActionPhase.Repeat },
        { ActionKind.Down, ActionPhase.Press },
        { ActionKind.Down, ActionPhase.Repeat },
        { ActionKind.Left, ActionPhase.Press },
        { ActionKind.Left, ActionPhase.Repeat },
        { ActionKind.Right, ActionPhase.Press },
        { ActionKind.Right, ActionPhase.Repeat },
        { ActionKind.Ok, ActionPhase.Press },
        { ActionKind.Ok, ActionPhase.Long },
        { ActionKind.Ok, ActionPhase.Repeat },
        { ActionKind.Back, ActionPhase.Press },
    };

    [Theory]
    [MemberData(nameof(OskActions))]
    public void Navigation_actions_go_to_the_keyboard_only(ActionKind kind, ActionPhase phase)
    {
        var orchestrator = WebWithOsk();
        var action = Act(kind, phase);

        var result = orchestrator.Handle(action);

        var sent = Assert.IsType<SendOskAction>(Assert.Single(result.Commands));
        Assert.Equal(1, sent.ShowId);
        Assert.Equal(action, sent.Action);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
        Assert.Null(result.Osk);
        Assert.DoesNotContain(result.Commands, command => command is SendPageAction or SendPageBack);
    }

    [Theory]
    [InlineData(ActionKind.Up, ActionPhase.Long)]
    [InlineData(ActionKind.Left, ActionPhase.Long)]
    [InlineData(ActionKind.Back, ActionPhase.Repeat)]
    [InlineData(ActionKind.Back, ActionPhase.Long)]
    [InlineData(ActionKind.Keyboard, ActionPhase.Repeat)]
    [InlineData(ActionKind.Keyboard, ActionPhase.Long)]
    public void Other_phases_of_actions_are_dropped_in_osk_mode(ActionKind kind, ActionPhase phase)
    {
        var orchestrator = WebWithOsk();

        var result = orchestrator.Handle(Act(kind, phase));

        AssertNothing(result);
        Assert.Null(result.Osk);
    }

    [Fact]
    public void Actions_in_osk_mode_keep_their_order_and_the_show_id_over_a_native_app()
    {
        var orchestrator = NativeWithOsk();

        var first = orchestrator.Handle(Act(ActionKind.Right));
        var second = orchestrator.Handle(Act(ActionKind.Ok));

        var a = Assert.IsType<SendOskAction>(Assert.Single(first.Commands));
        var b = Assert.IsType<SendOskAction>(Assert.Single(second.Commands));
        Assert.True(b.CmdId > a.CmdId);
        Assert.Equal(1, a.ShowId);
        Assert.Equal(1, b.ShowId);
    }

    [Fact]
    public void Action_after_the_keyboard_closed_does_not_reach_it()
    {
        var orchestrator = WebWithOsk();
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var result = orchestrator.Handle(Act(ActionKind.Up));

        Assert.IsType<SendPageAction>(Assert.Single(result.Commands));
    }

    // ── Home ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Home_in_osk_over_web_app_hides_first_then_leaves_the_app_with_one_routing()
    {
        var orchestrator = WebWithOsk();
        var home = Act(ActionKind.Home);

        var result = orchestrator.Handle(home);

        Assert.IsType<HideOsk>(result.Commands[0]);
        Assert.Equal(1, ((HideOsk)result.Commands[0]).ShowId);
        Assert.Contains(result.Commands, command => command is SendPagePause);
        Assert.Contains(result.Commands, command => command is ShowShell);
        var routing = Assert.Single(result.Commands.OfType<SetInputRouting>());
        AssertRouting(routing, InputMode.Shell, null, PointerPolicy.Blocked);
        Assert.Equal([home with { FromAppId = Netflix }], result.Actions);
        Assert.Equal(AppLifecycleState.Background, StateOf(result.Snapshot!, Netflix));
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Exit) with { Action = OskCloseAction.Home }, result.Osk);
    }

    [Fact]
    public void Home_in_osk_over_native_app_hides_first_and_runs_the_usual_home()
    {
        var orchestrator = NativeWithOsk(0x3C4D);

        var result = orchestrator.Handle(Act(ActionKind.Home));

        Assert.Equal(
            [typeof(HideOsk), typeof(MuteProcessTree), typeof(MinimizeWindow), typeof(ShowShell), typeof(SetInputRouting)],
            result.Commands.Select(command => command.GetType()));
        AssertRouting(result.Commands[^1], InputMode.Shell, null, PointerPolicy.Blocked);
        Assert.Equal(AppLifecycleState.Background, StateOf(result.Snapshot!, Plex));
        Assert.Single(result.Actions);
    }

    [Fact]
    public void After_home_the_keyboard_is_closed_and_keyboard_opens_it_over_the_home_screen()
    {
        var orchestrator = NativeWithOsk();
        orchestrator.Handle(Act(ActionKind.Home));

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 2, null, OskReasons.Keyboard) { Field = false }, result.Osk);
    }

    // ── The row a closed keyboard ends in; the cursor is not moved (ticket 8.15, superseded by 8.23, AD-8, R14) ──

    public static TheoryData<string> WebClosings => ["done", "back", "keyboard", "textFocusLost", "home"];

    private static OrchestratorResult CloseOsk(CoreOrchestrator orchestrator, string how) => how switch
    {
        "done" => orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Done)),
        "back" => orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Back)),
        "keyboard" => orchestrator.Handle(Act(ActionKind.Keyboard)),
        "textFocusLost" => orchestrator.Handle(Focus(active: false)),
        "home" => orchestrator.Handle(Act(ActionKind.Home)),
        _ => throw new ArgumentOutOfRangeException(nameof(how)),
    };

    /// <summary>The routing row the Input thread ends up with after the close: the last <c>SetInputRouting</c>, as <c>InputRoutingState</c> copies it.</summary>
    private static InputRouting RowAfter(OrchestratorResult result)
    {
        var routing = result.Commands.OfType<SetInputRouting>().Last();
        return new InputRouting(routing.Mode, routing.AppType, routing.Pointer, routing.Epoch, routing.ClipHwnd);
    }

    [Theory]
    [MemberData(nameof(WebClosings))]
    public void Every_close_of_the_keyboard_over_a_web_app_ends_in_a_row_outside_osk_with_a_blocked_pointer(string how)
    {
        var orchestrator = WebWithOsk();

        var row = RowAfter(CloseOsk(orchestrator, how));

        Assert.NotEqual(InputMode.Osk, row.Mode);
        Assert.Equal(PointerPolicy.Blocked, row.Pointer);
    }

    [Theory]
    [InlineData("done")]
    [InlineData("back")]
    [InlineData("keyboard")]
    public void A_close_of_the_keyboard_over_a_native_app_ends_in_a_row_with_an_allowed_pointer(string how)
    {
        var orchestrator = NativeWithOsk();

        var row = RowAfter(CloseOsk(orchestrator, how));

        Assert.Equal(PointerPolicy.Allowed, row.Pointer);
    }

    [Fact]
    public void Home_over_a_native_app_goes_to_the_shell_row_with_a_blocked_pointer()
    {
        var orchestrator = NativeWithOsk();

        var row = RowAfter(orchestrator.Handle(Act(ActionKind.Home)));

        Assert.Equal(InputMode.Shell, row.Mode);
        Assert.Equal(PointerPolicy.Blocked, row.Pointer);
    }

    [Fact]
    public void The_osk_row_itself_is_an_osk_mode_row()
    {
        var orchestrator = WebWithFocus();

        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(InputMode.Osk, RowAfter(opened).Mode);
    }

    // ── OskCloseRequested ────────────────────────────────────────────────────

    [Theory]
    [InlineData(OskCloseKey.Back, OskReasons.Back)]
    [InlineData(OskCloseKey.Done, OskReasons.Done)]
    public void Close_request_of_the_current_show_hides_and_restores_the_routing(OskCloseKey key, string reason)
    {
        var orchestrator = WebWithOsk();

        var result = orchestrator.Handle(new OskCloseRequested(1, key));

        Assert.Equal(1, Assert.IsType<HideOsk>(result.Commands[0]).ShowId);
        Assert.Equal(new SendPageOsk(result.Commands[0].CmdId + 1, Netflix, Active: false, AdoptionPending: false), result.Commands[1]);
        AssertRouting(result.Commands[2], InputMode.App, AppType.Web, PointerPolicy.Blocked);
        Assert.Equal(3, result.Commands.Count);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, reason) with { Action = key == OskCloseKey.Back ? OskCloseAction.Back : OskCloseAction.Done }, result.Osk);
    }

    /// <summary>Ticket 11.7 (DW-250, AD-9): the port gave up on a foreground window; the keyboard closes like "Gotowe" but the entry has no <c>action</c>.</summary>
    [Theory]
    [InlineData(Plex, AppType.Native, 0x3C4D)]
    [InlineData(Moonlight, AppType.Moonlight, 0x4D5E)]
    public void Target_lost_over_a_native_or_moonlight_window_hides_and_gives_the_routing_back_without_a_page_command(string appId, AppType appType, long hwnd)
    {
        var (orchestrator, _) = appType == AppType.Moonlight ? StartedWith(WebAndMoonlight()) : Started();
        Foreground(orchestrator, appId, hwnd);
        var show = Assert.IsType<ShowOsk>(orchestrator.Handle(Act(ActionKind.Keyboard)).Commands[0]);

        var result = orchestrator.Handle(new OskCloseRequested(show.ShowId, OskCloseKey.TargetLost));

        Assert.Equal([typeof(HideOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        Assert.Equal(show.ShowId, Assert.IsType<HideOsk>(result.Commands[0]).ShowId);
        AssertRouting(result.Commands[1], InputMode.App, appType, PointerPolicy.Allowed);
        Assert.DoesNotContain(result.Commands, command => command is SendPageOsk);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, show.ShowId, appId, OskReasons.TargetLost), result.Osk);
        Assert.Null(result.Osk!.Action);

        // The keyboard is closed: a second request of the same show, and every key after it, is the app's.
        var again = orchestrator.Handle(new OskCloseRequested(show.ShowId, OskCloseKey.TargetLost));
        AssertNothing(again);
        Assert.Equal(new OskTrace(OskTraceKind.Ignored, show.ShowId, null, OskReasons.StaleShowId), again.Osk);
    }

    [Fact]
    public void Target_lost_of_another_show_or_of_a_closed_keyboard_is_ignored_and_leaves_the_keyboard_open()
    {
        var orchestrator = NativeWithOsk();

        var other = orchestrator.Handle(new OskCloseRequested(99, OskCloseKey.TargetLost));
        AssertNothing(other);
        Assert.Equal(new OskTrace(OskTraceKind.Ignored, 99, null, OskReasons.StaleShowId), other.Osk);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands));

        var closedKeyboard = WebWithFocus();
        var late = closedKeyboard.Handle(new OskCloseRequested(1, OskCloseKey.TargetLost));
        AssertNothing(late);
        Assert.Equal(OskReasons.StaleShowId, late.Osk!.Reason);
    }

    [Fact]
    public void The_target_lost_reason_constant_equals_the_logged_string()
    {
        Assert.Equal("targetLost", OskReasons.TargetLost);
    }

    [Fact]
    public void Close_request_of_another_show_is_ignored_and_leaves_the_keyboard_open()
    {
        var orchestrator = WebWithFocus();
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var result = orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Done));

        AssertNothing(result);
        Assert.Equal(new OskTrace(OskTraceKind.Ignored, 1, null, OskReasons.StaleShowId), result.Osk);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands));
    }

    [Fact]
    public void Close_request_when_the_keyboard_is_closed_is_ignored()
    {
        var orchestrator = WebWithFocus();

        var result = orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Back));

        AssertNothing(result);
        Assert.Equal(new OskTrace(OskTraceKind.Ignored, 1, null, OskReasons.StaleShowId), result.Osk);
    }

    [Fact]
    public void Close_request_cannot_close_the_keyboard_twice()
    {
        var orchestrator = WebWithOsk();
        orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Done));

        var again = orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Done));

        AssertNothing(again);
        Assert.Equal(OskReasons.StaleShowId, again.Osk!.Reason);
    }

    [Fact]
    public void Text_focus_reported_again_after_a_deliberate_close_opens_a_new_show()
    {
        var orchestrator = WebWithOsk();
        orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Back));

        var reopened = orchestrator.Handle(Focus());

        Assert.Equal(2, Assert.IsType<ShowOsk>(reopened.Commands[0]).ShowId);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 2, Netflix, OskReasons.TextFocus) { Field = true }, reopened.Osk);
    }

    [Fact]
    public void Opening_the_keyboard_abandons_a_pending_back_and_its_late_answer_changes_nothing()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        var back = orchestrator.Handle(Act(ActionKind.Back));
        var sendBack = back.Commands.OfType<SendPageBack>().Single();
        var deadline = back.Commands.OfType<ScheduleTimer>().Single();

        var opened = orchestrator.Handle(Focus());

        Assert.IsType<ShowOsk>(opened.Commands[0]);
        Assert.Equal(deadline.TimerId, opened.Commands.OfType<CancelTimer>().Single().TimerId);
        var late = orchestrator.Handle(new PageBackAnswered(Netflix, sendBack.CmdId, Handled: false));
        Assert.Equal(BackOutcome.StaleAnswer, late.BackResolved!.Outcome);
        Assert.Empty(late.Commands);
        Assert.Null(late.Snapshot);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands));
    }

    // ── Exits of the app while the keyboard is open ──────────────────────────

    public static TheoryData<string> Exits => ["cdpLost", "processExited", "versionRejected", "resumed"];

    private static OrchestratorResult Exit(CoreOrchestrator orchestrator, string exit) => exit switch
    {
        "cdpLost" => orchestrator.Handle(new CdpLost(Netflix)),
        "processExited" => orchestrator.Handle(new ProcessExited(Netflix)),
        "versionRejected" => orchestrator.Handle(new PageVersionRejected(Netflix, 2)),
        "resumed" => orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC")),
        _ => throw new ArgumentOutOfRangeException(nameof(exit), exit, null),
    };

    [Theory]
    [MemberData(nameof(Exits))]
    public void Every_exit_hides_the_keyboard_first_and_leaves_the_routing_to_the_exit(string exit)
    {
        var orchestrator = WebWithOsk();

        var result = Exit(orchestrator, exit);

        var hide = Assert.IsType<HideOsk>(result.Commands[0]);
        Assert.Equal(1, hide.ShowId);
        Assert.Single(result.Commands.OfType<HideOsk>());
        var routing = Assert.Single(result.Commands.OfType<SetInputRouting>());
        Assert.Equal(InputMode.Shell, routing.Mode);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Exit), result.Osk);

        // Closed for good: neither a late request nor the next `Keyboard` finds a keyboard.
        Assert.Equal(OskReasons.StaleShowId, orchestrator.Handle(new OskCloseRequested(1, OskCloseKey.Back)).Osk!.Reason);
        Assert.Equal(OskTraceKind.Opened, orchestrator.Handle(Act(ActionKind.Keyboard)).Osk!.Kind);
    }

    [Fact]
    public void Exit_over_native_app_hides_first_of_all_commands()
    {
        var orchestrator = NativeWithOsk();

        var result = orchestrator.Handle(new ProcessExited(Plex));

        Assert.IsType<HideOsk>(result.Commands[0]);
        Assert.Single(result.Commands.OfType<HideOsk>());
        Assert.Equal(OskReasons.Exit, result.Osk!.Reason);
    }

    [Fact]
    public void Switch_from_outside_to_the_shell_hides_the_keyboard()
    {
        var lookup = new FakeLookup();
        var orchestrator = WebWithOskSettled(lookup);

        var observed = orchestrator.Handle(new ForegroundChanged(ShellHwnd, 10));
        var timer = Assert.Single(observed.Commands.OfType<ScheduleTimer>(), scheduled => scheduled.Owner == "foreground");
        var settled = orchestrator.Handle(new TimerElapsed(timer.TimerId));

        Assert.Equal(ForegroundOwner.Shell, settled.ForegroundSwitch!.Owner);
        Assert.IsType<HideOsk>(settled.Commands[0]);
        Assert.Equal(InputMode.Shell, Assert.Single(settled.Commands.OfType<SetInputRouting>()).Mode);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Exit), settled.Osk);
    }

    private static CoreOrchestrator WebWithOskSettled(IForegroundLookup lookup)
    {
        var orchestrator = StartedLooking(lookup);
        orchestrator.Handle(new LaunchApp(Netflix));
        var attached = orchestrator.Handle(new AppWindowAttached(Netflix, 0x1A2B, 4321, Adopted: false));
        foreach (var window in attached.Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }

        orchestrator.Handle(Focus());
        return orchestrator;
    }

    [Fact]
    public void Showing_and_hiding_do_not_bump_the_snapshot_revision()
    {
        var withOsk = WebWithOsk();
        withOsk.Handle(Act(ActionKind.Keyboard));
        var (without, _) = Started();
        Foreground(without, Netflix);

        var resumed = withOsk.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
        var expected = without.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Equal(AppLifecycleState.Background, StateOf(resumed.Snapshot!, Netflix));
        Assert.Equal(expected.Snapshot!.Rev, resumed.Snapshot!.Rev);
    }

    [Fact]
    public void Showing_and_hiding_change_no_transition_so_a_pending_foreground_decision_still_runs()
    {
        var orchestrator = WebWithOskSettled(new FakeLookup());
        var observed = orchestrator.Handle(new ForegroundChanged(ShellHwnd, 10));
        var timer = Assert.Single(observed.Commands.OfType<ScheduleTimer>(), scheduled => scheduled.Owner == "foreground");

        // The keyboard closes between the observation and its settling: no new decision, so the switch to the shell still happens.
        var closed = orchestrator.Handle(Act(ActionKind.Keyboard));
        var settled = orchestrator.Handle(new TimerElapsed(timer.TimerId));

        Assert.IsType<HideOsk>(closed.Commands[0]);
        Assert.Equal(ForegroundOwner.Shell, settled.ForegroundSwitch!.Owner);
    }

    // ── oskHwnd in SetManagedWindows ─────────────────────────────────────────

    [Fact]
    public void Known_osk_window_is_published_from_show_to_hide()
    {
        var lookup = new FakeLookup { OskHwnd = 0x7777 };
        var orchestrator = WebWithFocus(lookup);

        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));
        var during = orchestrator.Handle(Act(ActionKind.Up));
        var closed = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal([typeof(ShowOsk), typeof(SendPageOsk), typeof(SetInputRouting), typeof(SetManagedWindows)], opened.Commands.Select(command => command.GetType()));
        var shown = Assert.IsType<SetManagedWindows>(opened.Commands[3]);
        Assert.Equal(0x7777, shown.OskHwnd);
        Assert.Equal([new ManagedWindow(0x1A2B, 4321)], shown.Apps);
        Assert.IsType<SendOskAction>(Assert.Single(during.Commands));
        Assert.Equal([typeof(HideOsk), typeof(SendPageOsk), typeof(SetInputRouting), typeof(SetManagedWindows)], closed.Commands.Select(command => command.GetType()));
        var hidden = Assert.IsType<SetManagedWindows>(closed.Commands[3]);
        Assert.Null(hidden.OskHwnd);
        Assert.True(hidden.Epoch > shown.Epoch);
    }

    [Fact]
    public void Unknown_osk_window_is_never_published()
    {
        var orchestrator = WebWithFocus(new FakeLookup { OskHwnd = 0 });

        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));
        var closed = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.DoesNotContain(opened.Commands, command => command is SetManagedWindows);
        Assert.DoesNotContain(closed.Commands, command => command is SetManagedWindows);
    }

    [Fact]
    public void Lookup_without_an_osk_window_member_never_publishes_one()
    {
        var orchestrator = WebWithOskSettled(new ShellOnlyLookup());

        Assert.DoesNotContain(orchestrator.Handle(Act(ActionKind.Up)).Commands, command => command is SetManagedWindows);
        Assert.DoesNotContain(orchestrator.Handle(Act(ActionKind.Keyboard)).Commands, command => command is SetManagedWindows);
    }

    [Fact]
    public void Osk_window_learned_while_open_is_published_once_and_withdrawn_by_an_exit()
    {
        var lookup = new FakeLookup();
        var orchestrator = WebWithFocus(lookup);
        orchestrator.Handle(Act(ActionKind.Keyboard));

        lookup.OskHwnd = 0x7777;
        var learned = orchestrator.Handle(Act(ActionKind.Up));
        var again = orchestrator.Handle(Act(ActionKind.Up));
        var exit = orchestrator.Handle(new CdpLost(Netflix));

        Assert.Equal(0x7777, Assert.Single(learned.Commands.OfType<SetManagedWindows>()).OskHwnd);
        Assert.Empty(again.Commands.OfType<SetManagedWindows>());
        Assert.IsType<HideOsk>(exit.Commands[0]);
        Assert.Null(Assert.Single(exit.Commands.OfType<SetManagedWindows>()).OskHwnd);
    }

    // ── clipHwnd in SetInputRouting (ticket 8.6) ─────────────────────────────

    [Fact]
    public void Showing_the_keyboard_routes_osk_with_the_clip_hwnd_of_its_window_and_closing_it_routes_without_one()
    {
        var orchestrator = WebWithFocus(new FakeLookup { OskHwnd = 0x7777 });

        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));
        var closed = orchestrator.Handle(Act(ActionKind.Keyboard));

        var osk = Assert.Single(opened.Commands.OfType<SetInputRouting>());
        Assert.Equal(InputMode.Osk, osk.Mode);
        Assert.Equal(0x7777, osk.ClipHwnd);
        var back = Assert.Single(closed.Commands.OfType<SetInputRouting>());
        Assert.Equal(InputMode.App, back.Mode);
        Assert.Null(back.ClipHwnd);
    }

    [Fact]
    public void Every_show_carries_the_clip_hwnd_and_no_other_routing_does()
    {
        var orchestrator = WebWithFocus(new FakeLookup { OskHwnd = 0x7777 });

        var routings = new List<SetInputRouting>();
        routings.AddRange(orchestrator.Handle(Act(ActionKind.Keyboard)).Commands.OfType<SetInputRouting>());
        routings.AddRange(orchestrator.Handle(Act(ActionKind.Home)).Commands.OfType<SetInputRouting>());

        Assert.Equal(InputMode.Osk, routings[0].Mode);
        Assert.Equal(0x7777, routings[0].ClipHwnd);
        Assert.All(routings.Skip(1), routing => Assert.Null(routing.ClipHwnd));
        Assert.NotEmpty(routings.Skip(1));
    }

    [Fact]
    public void An_unknown_osk_window_routes_osk_without_a_clip_hwnd()
    {
        var orchestrator = WebWithFocus(new FakeLookup { OskHwnd = 0 });

        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));

        var osk = Assert.Single(opened.Commands.OfType<SetInputRouting>());
        Assert.Equal(InputMode.Osk, osk.Mode);
        Assert.Null(osk.ClipHwnd);
    }

    [Fact]
    public void A_lookup_without_an_osk_window_member_routes_osk_without_a_clip_hwnd()
    {
        var orchestrator = WebWithFocus(new ShellOnlyLookup());

        var osk = Assert.Single(orchestrator.Handle(Act(ActionKind.Keyboard)).Commands.OfType<SetInputRouting>());

        Assert.Equal(InputMode.Osk, osk.Mode);
        Assert.Null(osk.ClipHwnd);
    }

    // ── No text ──────────────────────────────────────────────────────────────

    [Fact]
    public void Osk_trace_has_no_text_property_besides_reason_and_app_id()
    {
        var strings = typeof(OskTrace).GetProperties()
            .Where(property => property.PropertyType == typeof(string))
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["AppId", "Reason"], strings);
    }
}
