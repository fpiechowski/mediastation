using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// Story 7.20 and ticket 8.9 (AD-7 "Kierunek DW-110", AD-8 "Bramka Keyboard", AD-9; DW-110, DW-254): a <c>web</c> app remembers its last <c>textFocus</c> fact in
/// <c>Starting</c>, <c>Foreground</c> and <c>Background</c>; leaving <c>Foreground</c> does not forget it, while a new document and the end of the app do.
/// Only a <c>true</c> reported in <c>Foreground</c> opens the keyboard; a fact remembered outside it only feeds the <c>Keyboard</c> gate.
/// </summary>
public class OrchestratorTextFocusTests
{
    private const long ShellHwnd = 0x500;
    private const string Netflix = "netflix";

    private sealed class FakeLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorTextFocusTests.ShellHwnd;
    }

    private static PageTextFocusReported Reported(bool active = true, string appId = Netflix) => new(appId, active);

    public static TheoryData<string> IgnoringStates => ["notRunning", "stopping", "failed"];

    public static TheoryData<string> RememberingStates => ["starting", "background"];

    private static CoreOrchestrator In(string state)
    {
        var (orchestrator, _) = Started();
        switch (state)
        {
            case "starting":
                orchestrator.Handle(new LaunchApp(Netflix));
                break;
            case "background":
                Background(orchestrator, Netflix);
                break;
            case "stopping":
                Background(orchestrator, Netflix);
                orchestrator.Handle(new CloseApp(Netflix));
                break;
            case "failed":
                Foreground(orchestrator, Netflix);
                orchestrator.Handle(new CdpLost(Netflix));
                break;
        }

        return orchestrator;
    }

    /// <summary>Foreground app with the fact remembered and the keyboard it opened already closed, so the tests below start in the <c>app</c> mode.</summary>
    private static CoreOrchestrator WithFocus()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);
        orchestrator.Handle(Reported());
        orchestrator.Handle(new Action(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Remote, 1));
        Assert.True(orchestrator.HasTextFocus(Netflix));
        return orchestrator;
    }

    private static void AssertNothingButTheEntry(OrchestratorResult result)
    {
        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
        Assert.Empty(result.WindowResultsLost);
        Assert.Null(result.Snapshot);
        Assert.Null(result.IgnoredIntent);
        Assert.Null(result.Foreground);
        Assert.Null(result.ForegroundSwitch);
        Assert.Null(result.BackResolved);
    }

    /// <summary>Ticket 2.3: only a page takes the fact, so a Moonlight app stays without a memory and without a keyboard.</summary>
    [Fact]
    public void Moonlight_app_is_ignored()
    {
        var (orchestrator, _) = StartedWithHosts(WebMoonlightAndNative(), new HashSet<AppType> { AppType.Web, AppType.Moonlight, AppType.Native });
        Foreground(orchestrator, "moonlight-pc");

        var result = orchestrator.Handle(Reported(appId: "moonlight-pc"));

        Assert.Equal(new TextFocusHandled("moonlight-pc", true, Ignored: true), result.TextFocus);
        Assert.False(orchestrator.HasTextFocus("moonlight-pc"));
        AssertNothingButTheEntry(result);
    }

    /// <summary>Ticket 11.16 (DW-281): a <c>web</c> app of a type with no host sits in <c>Unavailable</c> and takes no fact: the list of the allowed states refuses it.</summary>
    [Fact]
    public void A_web_app_in_unavailable_ignores_the_fact_and_opens_no_keyboard()
    {
        var withoutWeb = new HashSet<AppType> { AppType.Moonlight, AppType.Native };
        var (orchestrator, _) = StartedWithHosts(WebMoonlightAndNative(), withoutWeb);
        var launched = orchestrator.Handle(new LaunchApp(Netflix));
        Assert.Equal(AppLifecycleState.Unavailable, StateOf(Assert.IsType<ShellSnapshot>(launched.Snapshot), Netflix));

        var result = orchestrator.Handle(Reported());

        Assert.False(orchestrator.HasTextFocus(Netflix));
        AssertNothingButTheEntry(result);
        Assert.Empty(result.Commands.OfType<ShowOsk>());
        Assert.Null(result.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: true), result.TextFocus);
    }

    /// <summary>
    /// Ticket 11.16 (DW-281): one list of the allowed states for the fact and for its memory. A state added to <see cref="AppLifecycleState"/> is refused until
    /// somebody lists it here and in the Orchestrator, so this pins the list as it is.
    /// </summary>
    [Fact]
    public void Only_starting_foreground_and_background_remember_the_fact()
    {
        var remembering = Enum.GetValues<AppLifecycleState>().Where(CoreOrchestrator.RemembersTextFocus).ToArray();

        Assert.Equal([AppLifecycleState.Starting, AppLifecycleState.Foreground, AppLifecycleState.Background], remembering);
    }

    [Fact]
    public void Active_app_remembers_the_end_of_the_fact_without_commands_or_a_snapshot()
    {
        // The keyboard is closed here: with it open the end of the fact closes it (ticket 8.8, DW-227; OrchestratorOskClosingTests).
        var orchestrator = WithFocus();

        var result = orchestrator.Handle(Reported(active: false));

        Assert.False(orchestrator.HasTextFocus(Netflix));
        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled(Netflix, false, Ignored: false), result.TextFocus);
    }

    [Fact]
    public void Active_app_remembers_the_fact_and_opens_the_keyboard_without_a_snapshot()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, Netflix);

        var result = orchestrator.Handle(Reported());

        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: false), result.TextFocus);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Equal([typeof(ShowOsk), typeof(SendPageOsk), typeof(SetInputRouting)], result.Commands.Select(command => command.GetType()));
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Netflix, OskReasons.TextFocus) { Field = true }, result.Osk);
    }

    [Theory]
    [MemberData(nameof(IgnoringStates))]
    public void Fact_is_ignored_in_the_states_that_forget_the_memory(string state)
    {
        var orchestrator = In(state);

        var result = orchestrator.Handle(Reported());

        Assert.False(orchestrator.HasTextFocus(Netflix));
        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: true), result.TextFocus);
    }

    [Theory]
    [MemberData(nameof(RememberingStates))]
    public void Fact_outside_foreground_is_remembered_without_commands_or_a_snapshot(string state)
    {
        var orchestrator = In(state);

        var result = orchestrator.Handle(Reported());

        Assert.True(orchestrator.HasTextFocus(Netflix));
        AssertNothingButTheEntry(result);
        Assert.Null(result.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: false), result.TextFocus);
    }

    [Fact]
    public void False_in_background_forgets_the_memory_and_the_keyboard_gate_stays_shut_after_the_return()
    {
        var orchestrator = In("background");
        orchestrator.Handle(Reported());

        var result = orchestrator.Handle(Reported(active: false));

        Assert.False(orchestrator.HasTextFocus(Netflix));
        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled(Netflix, false, Ignored: false), result.TextFocus);
        orchestrator.Handle(new LaunchApp(Netflix));
        AssertKeyboardWithoutField(PressKeyboard(orchestrator));
    }

    [Fact]
    public void Fact_from_starting_sets_only_the_gate_when_the_app_reaches_foreground()
    {
        var orchestrator = In("starting");
        orchestrator.Handle(Reported());

        var attached = orchestrator.Handle(new AppWindowAttached(Netflix, 0x1A2B, 4321, Adopted: false));

        Assert.Equal(AppLifecycleState.Foreground, StateOf(attached.Snapshot!, Netflix));
        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.Empty(attached.Commands.OfType<ShowOsk>());
        Assert.Empty(attached.Commands.OfType<SendPageOsk>());
        Assert.Null(attached.Osk);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Netflix, OskReasons.Keyboard) { Field = true }, PressKeyboard(orchestrator).Osk);
    }

    private static OrchestratorResult PressKeyboard(CoreOrchestrator orchestrator) =>
        orchestrator.Handle(new Action(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Remote, 2));

    /// <summary>The <c>Keyboard</c> gate reads no field: the keyboard opens without a target (ticket 8.25), where it used to be ignored.</summary>
    private static void AssertKeyboardWithoutField(OrchestratorResult result)
    {
        Assert.Equal(OskTarget.None, Assert.IsType<ShowOsk>(result.Commands[0]).Target);
        Assert.Equal(false, result.Osk!.Field);
    }

    [Fact]
    public void Another_app_in_foreground_is_ignored_and_leaves_the_active_one_alone()
    {
        var orchestrator = WithFocus();

        var result = orchestrator.Handle(Reported(active: false, appId: "plex"));

        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.False(orchestrator.HasTextFocus("plex"));
        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled("plex", false, Ignored: true), result.TextFocus);
    }

    [Fact]
    public void App_in_background_remembers_the_fact_while_another_app_is_in_foreground()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, Netflix);
        var plex = Foreground(orchestrator, "plex", 0x3C4D);
        Assert.Equal(AppLifecycleState.Background, StateOf(plex, Netflix));
        Assert.Equal(AppLifecycleState.Foreground, StateOf(plex, "plex"));

        var result = orchestrator.Handle(Reported());

        AssertNothingButTheEntry(result);
        Assert.Null(result.Osk);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: false), result.TextFocus);
        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.False(orchestrator.HasTextFocus("plex"));
    }

    [Fact]
    public void Native_app_is_ignored_and_does_not_take_the_memory_from_the_web_one()
    {
        var orchestrator = WithFocus();

        Assert.True(orchestrator.Handle(Reported(appId: "plex")).TextFocus!.Ignored);

        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.False(orchestrator.HasTextFocus("plex"));
    }

    [Fact]
    public void Native_app_in_foreground_is_ignored()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "plex", 0x3C4D);

        var result = orchestrator.Handle(Reported(appId: "plex"));

        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled("plex", true, Ignored: true), result.TextFocus);
        Assert.False(orchestrator.HasTextFocus("plex"));
    }

    [Fact]
    public void Unknown_app_is_ignored()
    {
        var orchestrator = WithFocus();

        var result = orchestrator.Handle(Reported(appId: "nie-ma-takiej"));

        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.False(orchestrator.HasTextFocus("nie-ma-takiej"));
        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled("nie-ma-takiej", true, Ignored: true), result.TextFocus);
    }

    // `foreground` + `true` opens the keyboard (OrchestratorOskTests), so it is not a pure memory change.
    [Theory]
    [InlineData("foreground", false)]
    [InlineData("background", true)]
    public void Fact_changes_no_state_of_the_session(string state, bool active)
    {
        CoreOrchestrator Prepare()
        {
            var (orchestrator, _) = Started();
            if (state == "foreground")
            {
                Foreground(orchestrator, Netflix);
            }
            else
            {
                Background(orchestrator, Netflix);
            }

            return orchestrator;
        }

        var withFact = Prepare();
        var without = Prepare();
        withFact.Handle(Reported(active));

        // Następny krok ma ten sam `rev`, stan i komendy z tymi samymi `cmdId`, więc fakt niczego nie dołożył.
        var next = new SystemResumed("PBT_APMRESUMEAUTOMATIC");
        var after = withFact.Handle(next);
        var expected = without.Handle(next);
        Assert.Equal(ContractJson.Serialize(expected.Snapshot), ContractJson.Serialize(after.Snapshot));
        Assert.Equal(expected.Commands.Select(ContractJson.SerializeEnvelope), after.Commands.Select(ContractJson.SerializeEnvelope));
    }

    public static TheoryData<string> ExitsToBackground => ["home", "backOnRoot", "resumed"];

    public static TheoryData<string> EndsOfTheApp => ["cdpLost", "processExited", "versionRejected", "restart", "closeFromBackground"];

    private static void Leave(CoreOrchestrator orchestrator, string exit)
    {
        switch (exit)
        {
            case "home":
                ConfirmPause(orchestrator, orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1)));
                break;
            case "backOnRoot":
                var back = orchestrator.Handle(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 1));
                ConfirmPause(orchestrator, orchestrator.Handle(new PageBackAnswered(Netflix, back.Commands.OfType<SendPageBack>().Single().CmdId, false)));
                break;
            case "resumed":
                orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));
                break;
            case "cdpLost":
                orchestrator.Handle(new CdpLost(Netflix));
                break;
            case "processExited":
                orchestrator.Handle(new ProcessExited(Netflix));
                break;
            case "versionRejected":
                orchestrator.Handle(new PageVersionRejected(Netflix, 2));
                break;
            case "restart":
                orchestrator.Handle(new CdpLost(Netflix));
                orchestrator.Handle(new RestartApp(Netflix));
                break;
            case "closeFromBackground":
                Leave(orchestrator, "home");
                orchestrator.Handle(new CloseApp(Netflix));
                break;
        }
    }

    [Theory]
    [MemberData(nameof(ExitsToBackground))]
    public void Leaving_foreground_for_background_keeps_the_fact(string exit)
    {
        var orchestrator = WithFocus();

        Leave(orchestrator, exit);

        Assert.True(orchestrator.HasTextFocus(Netflix));
    }

    [Theory]
    [MemberData(nameof(EndsOfTheApp))]
    public void Failure_and_stop_forget_the_fact_and_the_next_one_is_ignored(string exit)
    {
        var orchestrator = WithFocus();

        Leave(orchestrator, exit);

        Assert.False(orchestrator.HasTextFocus(Netflix));
        if (exit != "restart")
        {
            Assert.True(orchestrator.Handle(Reported()).TextFocus!.Ignored);
            Assert.False(orchestrator.HasTextFocus(Netflix));
        }
    }

    [Fact]
    public void Stopping_to_not_running_leaves_no_memory()
    {
        var orchestrator = WithFocus();
        Leave(orchestrator, "home");
        Assert.True(orchestrator.HasTextFocus(Netflix));

        var close = orchestrator.Handle(new CloseApp(Netflix));
        Assert.False(orchestrator.HasTextFocus(Netflix));
        Assert.True(orchestrator.Handle(Reported()).TextFocus!.Ignored);

        var stop = Assert.Single(ConfirmClose(orchestrator, close).Commands.OfType<StopApp>());
        var stopped = orchestrator.Handle(new CommandCompleted(stop.CmdId));

        Assert.Equal(AppLifecycleState.NotRunning, StateOf(stopped.Snapshot!, Netflix));
        Assert.False(orchestrator.HasTextFocus(Netflix));
        Assert.True(orchestrator.Handle(Reported()).TextFocus!.Ignored);
    }

    [Fact]
    public void External_switch_keeps_the_fact_after_the_step_that_leaves_foreground()
    {
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new LaunchApp(Netflix));
        var attached = orchestrator.Handle(new AppWindowAttached(Netflix, 0x1A2B, 4321, Adopted: false));
        foreach (var window in attached.Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }

        orchestrator.Handle(Reported());
        orchestrator.Handle(Keyboard());
        Assert.True(orchestrator.HasTextFocus(Netflix));

        var observed = orchestrator.Handle(new ForegroundChanged(ShellHwnd, 10));
        Assert.True(orchestrator.HasTextFocus(Netflix));
        var timer = Assert.Single(observed.Commands.OfType<ScheduleTimer>(), scheduled => scheduled.Owner == "foreground");

        var settled = orchestrator.Handle(new TimerElapsed(timer.TimerId));

        Assert.Equal(ForegroundOwner.Shell, settled.ForegroundSwitch!.Owner);
        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.Empty(settled.Commands.OfType<ShowOsk>());
    }

    private static Action Keyboard() => new(ActionKind.Keyboard, ActionPhase.Press, ActionSource.Remote, 2);

    [Fact]
    public void Return_by_tile_sets_only_the_gate_and_the_keyboard_button_opens_the_keyboard()
    {
        var orchestrator = WithFocus();
        ConfirmPause(orchestrator, orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1)));
        Assert.True(orchestrator.HasTextFocus(Netflix));

        var back = orchestrator.Handle(new LaunchApp(Netflix));

        Assert.Equal(AppLifecycleState.Foreground, StateOf(back.Snapshot!, Netflix));
        Assert.True(orchestrator.HasTextFocus(Netflix));
        Assert.Empty(back.Commands.OfType<ShowOsk>());
        Assert.Empty(back.Commands.OfType<SendPageOsk>());
        Assert.Null(back.Osk);

        var opened = PressKeyboard(orchestrator);
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 2, Netflix, OskReasons.Keyboard) { Field = true }, opened.Osk);
        Assert.Equal([typeof(ShowOsk), typeof(SendPageOsk), typeof(SetInputRouting)], opened.Commands.Select(command => command.GetType()));
    }

    [Fact]
    public void Return_from_background_keeps_working_after_the_page_reports_nothing()
    {
        var orchestrator = WithFocus();
        ConfirmPause(orchestrator, orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1)));
        orchestrator.Handle(new LaunchApp(Netflix));

        // The page repeats no fact on the return (AD-7), so the Keyboard gate rests on the remembered one alone.
        var result = PressKeyboard(orchestrator);

        Assert.Equal(new OskTrace(OskTraceKind.Opened, 2, Netflix, OskReasons.Keyboard) { Field = true }, result.Osk);
    }

    [Fact]
    public void Home_over_an_open_keyboard_and_the_late_false_leave_the_gate_shut()
    {
        var orchestrator = WithFocus();
        var opened = PressKeyboard(orchestrator);
        Assert.Equal(OskTraceKind.Opened, opened.Osk!.Kind);

        // Home hides the keyboard, the page then takes the field down (`osk{false}` -> `blur()`), and the late `false` arrives in `Background`.
        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 3));
        Assert.Single(home.Commands.OfType<HideOsk>());
        ConfirmPause(orchestrator, home);
        Assert.True(orchestrator.HasTextFocus(Netflix));
        var late = orchestrator.Handle(Reported(active: false));
        Assert.Equal(new TextFocusHandled(Netflix, false, Ignored: false), late.TextFocus);
        Assert.False(orchestrator.HasTextFocus(Netflix));

        orchestrator.Handle(new LaunchApp(Netflix));
        AssertKeyboardWithoutField(PressKeyboard(orchestrator));
    }

    [Fact]
    public void Fact_reported_after_the_return_in_foreground_opens_the_keyboard_as_before()
    {
        var orchestrator = WithFocus();
        ConfirmPause(orchestrator, orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1)));
        orchestrator.Handle(new LaunchApp(Netflix));

        var result = orchestrator.Handle(Reported());

        Assert.Equal(new OskTrace(OskTraceKind.Opened, 2, Netflix, OskReasons.TextFocus) { Field = true }, result.Osk);
    }

    [Fact]
    public void New_session_of_a_backgrounded_app_forgets_the_fact()
    {
        var orchestrator = WithFocus();
        Leave(orchestrator, "home");
        Assert.True(orchestrator.HasTextFocus(Netflix));

        orchestrator.Handle(new PageSessionReady(Netflix));

        Assert.False(orchestrator.HasTextFocus(Netflix));
        orchestrator.Handle(new LaunchApp(Netflix));
        AssertKeyboardWithoutField(PressKeyboard(orchestrator));
    }

    [Fact]
    public void New_session_of_the_app_forgets_the_fact()
    {
        var orchestrator = WithFocus();

        var result = orchestrator.Handle(new PageSessionReady(Netflix));

        Assert.False(orchestrator.HasTextFocus(Netflix));
        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void Session_of_another_app_leaves_the_fact()
    {
        var orchestrator = WithFocus();

        orchestrator.Handle(new PageSessionReady("plex"));

        Assert.True(orchestrator.HasTextFocus(Netflix));
    }

    [Fact]
    public void New_session_in_background_still_sends_pause()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, Netflix);

        Assert.Single(orchestrator.Handle(new PageSessionReady(Netflix)).Commands.OfType<SendPagePause>());
    }

    [Fact]
    public void Fact_after_hello_of_the_new_document_counts()
    {
        var orchestrator = WithFocus();
        orchestrator.Handle(new PageSessionReady(Netflix));

        orchestrator.Handle(Reported());

        Assert.True(orchestrator.HasTextFocus(Netflix));
    }
}
