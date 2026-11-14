using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Story 7.20 (AD-7, AD-9): fakt <c>textFocus</c> liczy się tylko dla aplikacji w <c>Foreground</c>, a każde wyjście z niego i nowa sesja go kasują.</summary>
public class OrchestratorTextFocusTests
{
    private const long ShellHwnd = 0x500;
    private const string Netflix = "netflix";

    private sealed class FakeLookup : IForegroundLookup
    {
        public long ShellHwnd => OrchestratorTextFocusTests.ShellHwnd;
    }

    private static PageTextFocusReported Reported(bool active = true, string appId = Netflix) => new(appId, active);

    public static TheoryData<string> InactiveStates => ["notRunning", "starting", "background", "stopping", "failed"];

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
        Assert.Equal(new OskTrace(OskTraceKind.Opened, 1, Netflix, OskReasons.TextFocus), result.Osk);
    }

    [Theory]
    [MemberData(nameof(InactiveStates))]
    public void Inactive_app_is_ignored_in_every_state(string state)
    {
        var orchestrator = In(state);

        var result = orchestrator.Handle(Reported());

        Assert.False(orchestrator.HasTextFocus(Netflix));
        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: true), result.TextFocus);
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
    public void App_in_background_is_ignored_while_another_app_is_in_foreground()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, Netflix);
        var plex = Foreground(orchestrator, "plex", 0x3C4D);
        Assert.Equal(AppLifecycleState.Background, StateOf(plex, Netflix));
        Assert.Equal(AppLifecycleState.Foreground, StateOf(plex, "plex"));

        var result = orchestrator.Handle(Reported());

        AssertNothingButTheEntry(result);
        Assert.Equal(new TextFocusHandled(Netflix, true, Ignored: true), result.TextFocus);
        Assert.False(orchestrator.HasTextFocus(Netflix));
        Assert.False(orchestrator.HasTextFocus("plex"));
    }

    [Fact]
    public void Inactive_app_does_not_take_the_memory_from_the_active_one()
    {
        var orchestrator = WithFocus();

        Assert.True(orchestrator.Handle(Reported(appId: "plex")).TextFocus!.Ignored);

        Assert.True(orchestrator.HasTextFocus(Netflix));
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

    public static TheoryData<string> Exits => ["home", "backOnRoot", "resumed", "cdpLost", "processExited", "versionRejected", "restart"];

    private static void Leave(CoreOrchestrator orchestrator, string exit)
    {
        switch (exit)
        {
            case "home":
                orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
                break;
            case "backOnRoot":
                var back = orchestrator.Handle(new Action(ActionKind.Back, ActionPhase.Press, ActionSource.Remote, 1));
                orchestrator.Handle(new PageBackAnswered(Netflix, back.Commands.OfType<SendPageBack>().Single().CmdId, false));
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
        }
    }

    [Theory]
    [MemberData(nameof(Exits))]
    public void Every_exit_from_foreground_forgets_the_fact(string exit)
    {
        var orchestrator = WithFocus();

        Leave(orchestrator, exit);

        Assert.False(orchestrator.HasTextFocus(Netflix));
    }

    [Fact]
    public void External_switch_forgets_the_fact_in_the_step_that_leaves_foreground()
    {
        var orchestrator = new CoreOrchestrator(TwoApps(), new FakeTimeProvider(T0), new FakeLookup());
        orchestrator.Handle(new OrchestratorStarted());
        orchestrator.Handle(new LaunchApp(Netflix));
        var attached = orchestrator.Handle(new AppWindowAttached(Netflix, 0x1A2B, 4321));
        foreach (var window in attached.Commands.OfType<WindowCommand>())
        {
            orchestrator.Handle(new CommandCompleted(window.CmdId));
        }

        orchestrator.Handle(Reported());
        Assert.True(orchestrator.HasTextFocus(Netflix));

        var observed = orchestrator.Handle(new ForegroundChanged(ShellHwnd, 10));
        Assert.True(orchestrator.HasTextFocus(Netflix));
        var timer = Assert.Single(observed.Commands.OfType<ScheduleTimer>(), scheduled => scheduled.Owner == "foreground");

        var settled = orchestrator.Handle(new TimerElapsed(timer.TimerId));

        Assert.Equal(ForegroundOwner.Shell, settled.ForegroundSwitch!.Owner);
        Assert.False(orchestrator.HasTextFocus(Netflix));
    }

    [Fact]
    public void Return_to_foreground_stays_without_focus_until_the_page_reports_again()
    {
        var orchestrator = WithFocus();
        var home = orchestrator.Handle(new Action(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1));
        ConfirmPause(orchestrator, home);

        // Fokus okna: Chromium daje `focusout` z aplikacji już nieaktywnej, a pamięć skasowało samo wyjście.
        Assert.True(orchestrator.Handle(Reported(active: false)).TextFocus!.Ignored);
        var back = orchestrator.Handle(new LaunchApp(Netflix));

        Assert.Equal(AppLifecycleState.Foreground, StateOf(back.Snapshot!, Netflix));
        Assert.False(orchestrator.HasTextFocus(Netflix));

        Assert.False(orchestrator.Handle(Reported()).TextFocus!.Ignored);
        Assert.True(orchestrator.HasTextFocus(Netflix));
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
