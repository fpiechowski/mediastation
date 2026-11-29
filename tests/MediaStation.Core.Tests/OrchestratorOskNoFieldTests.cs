using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Input;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Ticket 8.25 (AD-8 "Klawiatura bez pola", AD-9 "Wskazówka bez pola", DW-286): the <c>Keyboard</c> button opens and closes the on-screen keyboard always, with
/// or without a field. A keyboard without a target (<see cref="OskTargetKind.None"/>) over a <c>web</c> app, a <c>moonlight</c>/<c>native</c> app or the home
/// screen; a field that shows up later (<see cref="SetOskTarget"/>); DW-227 only with a field; the home screen's <c>shellOsk</c> in the snapshot.
/// </summary>
public class OrchestratorOskNoFieldTests
{
    private const long ShellHwnd = 0x500;
    private const long OskHwnd = 0x900;
    private const string Netflix = "netflix";
    private const string Plex = "plex";

    private sealed class FakeLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorOskNoFieldTests.ShellHwnd;

        public long OskHwnd { get; set; } = OrchestratorOskNoFieldTests.OskHwnd;
    }

    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press) => new(kind, phase, ActionSource.Remote, 5);

    private static PageTextFocusReported Focus(bool active = true, string appId = Netflix) => new(appId, active);

    /// <summary>Netflix in <c>Foreground</c>, no field reported, the keyboard opened by <c>Keyboard</c> (show 1, no target).</summary>
    private static CoreOrchestrator WebBare()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));
        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(opened.Commands[0]).Target);
        return orchestrator;
    }

    /// <summary>The home screen with the keyboard open over it (show 1).</summary>
    private static CoreOrchestrator ShellBare()
    {
        var (orchestrator, _) = Started();
        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));
        Assert.True(opened.Snapshot!.ShellOsk);
        return orchestrator;
    }

    // ── Opening (the matrix of the entry) ────────────────────────────────────────

    [Fact]
    public void The_routing_of_a_keyboard_without_a_field_carries_the_window_of_the_keyboard()
    {
        var lookup = new FakeLookup();
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), lookup);
        orchestrator.Handle(new OrchestratorStarted());
        Foreground(orchestrator, Netflix);

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        var routing = result.Commands.OfType<SetInputRouting>().Single();
        Assert.Equal(InputMode.Osk, routing.Mode);
        Assert.Equal(AppType.Web, routing.AppType);
        Assert.Equal(PointerPolicy.Allowed, routing.Pointer);
        Assert.Equal(OskHwnd, routing.ClipHwnd);
        Assert.NotNull(Assert.Single(result.Commands.OfType<ShowOsk>()));
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void Keyboard_over_the_home_screen_routes_osk_with_no_app_type_and_the_window_of_the_keyboard()
    {
        var lookup = new FakeLookup();
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), lookup);
        orchestrator.Handle(new OrchestratorStarted());

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal([typeof(ShowOsk), typeof(SetInputRouting), typeof(SetManagedWindows)], result.Commands.Select(command => command.GetType()));
        Assert.Equal(OskTarget.None, ((ShowOsk)result.Commands[0]).Target);
        Assert.Equal(OskHwnd, ((SetManagedWindows)result.Commands[2]).OskHwnd);
        var routing = Assert.IsType<SetInputRouting>(result.Commands[1]);
        Assert.Equal(InputMode.Osk, routing.Mode);
        Assert.Null(routing.AppType);
        Assert.Equal(PointerPolicy.Allowed, routing.Pointer);
        Assert.Equal(OskHwnd, routing.ClipHwnd);
        Assert.True(result.Snapshot!.ShellOsk);
    }

    [Fact]
    public void Keyboard_while_an_app_is_still_starting_opens_the_keyboard_over_the_home_screen()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp(Netflix));

        // The app is in `Starting` and the mode is still `shell`: the button opens the keyboard over the home screen, which the app then closes when it reaches the foreground.
        var result = orchestrator.Handle(Act(ActionKind.Keyboard));
        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        Assert.Null(result.Osk!.AppId);
    }

    [Fact]
    public void Snapshot_says_shell_osk_only_over_the_home_screen()
    {
        var (orchestrator, started) = Started();
        Assert.False(started.ShellOsk);

        var shell = orchestrator.Handle(Act(ActionKind.Keyboard));
        Assert.True(shell.Snapshot!.ShellOsk);
        Assert.Equal(started.Rev + 1, shell.Snapshot.Rev);

        var closed = orchestrator.Handle(Act(ActionKind.Keyboard));
        Assert.False(closed.Snapshot!.ShellOsk);
        Assert.Equal(shell.Snapshot.Rev + 1, closed.Snapshot.Rev);

        var (web, _) = Started();
        Foreground(web, Netflix);
        Assert.Null(web.Handle(Act(ActionKind.Keyboard)).Snapshot);
        Assert.Null(web.Handle(Act(ActionKind.Keyboard)).Snapshot);
    }

    // ── Closing ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Keyboard_closes_the_keyboard_without_a_field_over_the_app_and_gives_the_routing_back()
    {
        var orchestrator = WebBare();

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal([typeof(HideOsk), typeof(SendPageOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        Assert.Equal(1, ((HideOsk)result.Commands[0]).ShowId);
        Assert.False(((SendPageOsk)result.Commands[1]).Active);
        var routing = (SetInputRouting)result.Commands[2];
        Assert.Equal(InputMode.App, routing.Mode);
        Assert.Equal(AppType.Web, routing.AppType);
        Assert.Null(result.Snapshot);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.Keyboard) { Action = OskCloseAction.Keyboard }, result.Osk);
    }

    [Fact]
    public void Keyboard_closes_the_keyboard_over_the_home_screen_with_the_shell_routing_and_a_snapshot()
    {
        var orchestrator = ShellBare();

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal([typeof(HideOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        var routing = (SetInputRouting)result.Commands[1];
        Assert.Equal(InputMode.Shell, routing.Mode);
        Assert.Null(routing.AppType);
        Assert.Equal(PointerPolicy.Blocked, routing.Pointer);
        Assert.False(result.Snapshot!.ShellOsk);
        Assert.Empty(result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, null, OskReasons.Keyboard) { Action = OskCloseAction.Keyboard }, result.Osk);
    }

    [Theory]
    [InlineData(OskCloseKey.Back, OskReasons.Back, OskCloseAction.Back)]
    [InlineData(OskCloseKey.Done, OskReasons.Done, OskCloseAction.Done)]
    public void The_panel_closes_the_keyboard_over_the_home_screen_like_over_an_app(OskCloseKey key, string reason, OskCloseAction action)
    {
        var orchestrator = ShellBare();

        var result = orchestrator.Handle(new OskCloseRequested(1, key));

        Assert.Equal([typeof(HideOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        Assert.Equal(InputMode.Shell, ((SetInputRouting)result.Commands[1]).Mode);
        Assert.False(result.Snapshot!.ShellOsk);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, null, reason) { Action = action }, result.Osk);
    }

    [Fact]
    public void Home_over_the_home_screen_hides_the_keyboard_then_runs_the_usual_home_with_one_snapshot()
    {
        var orchestrator = ShellBare();
        var home = Act(ActionKind.Home);

        var result = orchestrator.Handle(home);

        Assert.IsType<HideOsk>(result.Commands[0]);
        var routing = Assert.Single(result.Commands.OfType<SetInputRouting>());
        Assert.Equal(InputMode.Shell, routing.Mode);
        Assert.Contains(result.Commands, command => command is ShowShell);
        Assert.True(result.Commands.Select(command => command.GetType()).ToList().IndexOf(typeof(SetInputRouting)) < result.Commands.Select(command => command.GetType()).ToList().IndexOf(typeof(ShowShell)));
        Assert.False(result.Snapshot!.ShellOsk);
        Assert.Equal([home], result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, null, OskReasons.Exit) { Action = OskCloseAction.Home }, result.Osk);
    }

    [Fact]
    public void Home_over_the_home_screen_builds_one_snapshot_only()
    {
        var (orchestrator, started) = Started();
        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));

        var result = orchestrator.Handle(Act(ActionKind.Home));

        Assert.Equal(opened.Snapshot!.Rev + 1, result.Snapshot!.Rev);
        Assert.True(started.Rev < opened.Snapshot.Rev);
    }

    [Fact]
    public void Actions_of_the_panel_go_to_the_keyboard_only_over_the_home_screen()
    {
        var orchestrator = ShellBare();

        var down = orchestrator.Handle(Act(ActionKind.Down));
        var ok = orchestrator.Handle(Act(ActionKind.Ok));

        Assert.Equal(1, Assert.IsType<SendOskAction>(Assert.Single(down.Commands)).ShowId);
        Assert.IsType<SendOskAction>(Assert.Single(ok.Commands));
        Assert.Empty(down.Actions);
        Assert.Empty(ok.Actions);
        Assert.Null(down.Snapshot);
    }

    // ── The exit grid over the home screen ───────────────────────────────────────

    [Fact]
    public void An_app_that_reaches_foreground_over_the_open_home_screen_keyboard_closes_it_first_without_a_page_message()
    {
        var orchestrator = ShellBare();

        orchestrator.Handle(new LaunchApp(Netflix));
        var attached = orchestrator.Handle(new AppWindowAttached(Netflix, 0x1A2B, 4321, Adopted: false));

        var hide = Assert.Single(attached.Commands.OfType<HideOsk>());
        Assert.Equal(1, hide.ShowId);
        Assert.Same(hide, attached.Commands[0]);
        Assert.DoesNotContain(attached.Commands, command => command is SendPageOsk { Active: false });
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, null, OskReasons.Exit), attached.Osk);
        Assert.False(attached.Snapshot!.ShellOsk);
        Assert.Equal(AppLifecycleState.Foreground, StateOf(attached.Snapshot, Netflix));
    }

    [Fact]
    public void The_keyboard_over_the_home_screen_survives_steps_that_do_not_bring_an_app_to_foreground()
    {
        var orchestrator = ShellBare();

        var result = orchestrator.Handle(new PageTextFocusReported(Netflix, true));
        var back = orchestrator.Handle(Act(ActionKind.Back));

        Assert.Null(result.Osk);
        Assert.Empty(result.Commands.OfType<HideOsk>());
        Assert.IsType<SendOskAction>(Assert.Single(back.Commands));
    }

    [Fact]
    public void A_resume_over_the_open_home_screen_keyboard_keeps_it_and_its_snapshot_says_so()
    {
        var orchestrator = ShellBare();

        var resumed = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        // No app was in the foreground, so the mode is still `osk` and the keyboard has nothing to leave: it stays, and so does `shellOsk`.
        // The wake still shows the shell (ticket 14.13): the keyboard has the topmost flag, so it stays over the shell.
        Assert.IsType<ShowShell>(Assert.Single(resumed.Commands));
        Assert.Empty(resumed.Commands.OfType<HideOsk>());
        Assert.True(resumed.Snapshot!.ShellOsk);
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Down)).Commands));
    }

    [Fact]
    public void The_exit_of_a_background_app_over_the_open_home_screen_keyboard_leaves_it_open()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, Netflix);
        var opened = orchestrator.Handle(Act(ActionKind.Keyboard));
        Assert.True(opened.Snapshot!.ShellOsk);

        var exited = orchestrator.Handle(new ProcessExited(Netflix));

        Assert.Empty(exited.Commands.OfType<HideOsk>());
        Assert.True(exited.Snapshot is null || exited.Snapshot.ShellOsk);
        Assert.IsType<HideOsk>(orchestrator.Handle(Act(ActionKind.Keyboard)).Commands[0]);
    }

    // ── A field that shows up later ──────────────────────────────────────────────

    [Fact]
    public void A_field_after_the_keyboard_opened_without_one_gives_the_same_show_a_web_target_and_nothing_else()
    {
        var orchestrator = WebBare();

        var result = orchestrator.Handle(Focus());

        var set = Assert.IsType<SetOskTarget>(Assert.Single(result.Commands));
        Assert.Equal(1, set.ShowId);
        Assert.Equal(OskTarget.Web(Netflix), set.Target);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal(new OskTrace(OskTraceKind.FieldGained, 1, Netflix, OskReasons.TextFocus), result.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: false), result.TextFocus);
        Assert.True(orchestrator.HasTextFocus(Netflix));
    }

    [Fact]
    public void After_the_late_field_the_next_fact_and_the_panel_behave_as_with_a_field_from_the_start()
    {
        var orchestrator = WebBare();
        orchestrator.Handle(Focus());

        var again = orchestrator.Handle(Focus());
        var navigation = orchestrator.Handle(Act(ActionKind.Down));

        Assert.Empty(again.Commands);
        Assert.Null(again.Osk);
        Assert.Equal(1, Assert.IsType<SendOskAction>(Assert.Single(navigation.Commands)).ShowId);
    }

    [Fact]
    public void Dw227_closes_only_a_keyboard_with_a_field_so_a_bare_one_only_forgets_the_fact()
    {
        var orchestrator = WebBare();

        var lost = orchestrator.Handle(Focus(active: false));

        Assert.Empty(lost.Commands);
        Assert.Null(lost.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, false, Ignored: false), lost.TextFocus);
        Assert.False(orchestrator.HasTextFocus(Netflix));

        // The keyboard stays open: the panel still takes Actions and the button closes it.
        Assert.IsType<SendOskAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Right)).Commands));
        Assert.IsType<HideOsk>(orchestrator.Handle(Act(ActionKind.Keyboard)).Commands[0]);
    }

    [Fact]
    public void Dw227_closes_the_keyboard_after_a_late_field_is_lost()
    {
        var orchestrator = WebBare();
        orchestrator.Handle(Focus());

        var lost = orchestrator.Handle(Focus(active: false));

        Assert.Equal([typeof(HideOsk), typeof(SendPageOsk), typeof(SetInputRouting)], lost.Commands.Select(command => command.GetType()));
        Assert.Equal(new OskTrace(OskTraceKind.Closed, 1, Netflix, OskReasons.TextFocusLost), lost.Osk);
    }

    [Fact]
    public void A_field_of_another_app_or_an_app_in_the_background_gives_no_target()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var other = orchestrator.Handle(Focus(appId: Plex));

        Assert.Empty(other.Commands);
        Assert.Null(other.Osk);

        // A field remembered outside Foreground never opens or changes anything either (AD-7): the app comes back with its fact and no target.
        var (second, _) = Started();
        Background(second, Netflix);
        var remembered = second.Handle(Focus());
        Assert.Empty(remembered.Commands);
        Assert.Null(remembered.Osk);
    }

    [Fact]
    public void A_field_never_gives_a_target_to_a_keyboard_over_a_native_app_or_the_home_screen()
    {
        var (native, _) = Started();
        Foreground(native, Plex, 0);
        native.Handle(Act(ActionKind.Keyboard));
        var shell = ShellBare();

        Assert.Empty(native.Handle(Focus(appId: Plex)).Commands);
        Assert.Empty(shell.Handle(Focus()).Commands);
    }

    [Fact]
    public void A_field_with_the_keyboard_closed_opens_it_with_the_field_as_before()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);

        var opened = orchestrator.Handle(Focus());

        Assert.Equal(OskTarget.Web(Netflix), Assert.IsType<ShowOsk>(opened.Commands[0]).Target);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Netflix, OskReasons.TextFocus) { Field = true }, opened.Osk);
    }

    [Fact]
    public void A_late_field_changes_nothing_in_the_show_numbering()
    {
        var orchestrator = WebBare();
        orchestrator.Handle(Focus());
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var next = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(2, Assert.IsType<ShowOsk>(next.Commands[0]).ShowId);
        Assert.Equal(OskTarget.Web(Netflix), ((ShowOsk)next.Commands[0]).Target);
    }

    // ── The other types ──────────────────────────────────────────────────────────

    [Fact]
    public void Keyboard_over_a_native_app_with_a_window_still_targets_the_window_and_without_one_has_no_target()
    {
        var (withWindow, _) = Started();
        Foreground(withWindow, Plex, 0x3C4D);
        var (without, _) = Started();
        Foreground(without, Plex, 0);

        var typed = withWindow.Handle(Act(ActionKind.Keyboard));
        var bare = without.Handle(Act(ActionKind.Keyboard));

        Assert.Equal(OskTarget.Foreground(0x3C4D), ((ShowOsk)typed.Commands[0]).Target);
        Assert.Equal(true, typed.Osk!.Field);
        Assert.Equal(OskTarget.None, ((ShowOsk)bare.Commands[0]).Target);
        Assert.Equal(false, bare.Osk!.Field);
        Assert.DoesNotContain(bare.Commands, command => command is SendPageOsk);
    }

    [Fact]
    public void Closing_the_keyboard_over_a_native_app_without_a_window_gives_the_routing_back()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Plex, 0);
        orchestrator.Handle(Act(ActionKind.Keyboard));

        var result = orchestrator.Handle(Act(ActionKind.Keyboard));

        Assert.Equal([typeof(HideOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        var routing = (SetInputRouting)result.Commands[1];
        Assert.Equal(InputMode.App, routing.Mode);
        Assert.Equal(AppType.Native, routing.AppType);
    }

    [Fact]
    public void The_osk_trace_records_hold_no_text_property()
    {
        Assert.DoesNotContain(typeof(OskTrace).GetProperties(), property => property.PropertyType == typeof(string) && property.Name is not (nameof(OskTrace.AppId) or nameof(OskTrace.Reason)));
    }
}
