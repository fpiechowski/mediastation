using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using ContractAction = MediaStation.Core.Contracts.Action;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Fakt <c>playback</c> (AD-7, R14): Orchestrator bierze z niego tytuł na kafelek, a fakt nie daje komend ani zmiany stanu.</summary>
public class OrchestratorPlaybackTests
{
    private const string X = "Tytuł X";
    private const string Y = "Tytuł Y";

    private static PagePlaybackReported Reported(string? title = X, string appId = "netflix", PagePlaybackState state = PagePlaybackState.Playing) =>
        new(appId, new PagePlayback(state, 1, 0, title, PagePlaybackKind.Film, "1", null, null, null, null));

    public static TheoryData<string> LiveStates => ["starting", "foreground", "background"];

    public static TheoryData<string> LateStates => ["notRunning", "stopping", "failed"];

    private static CoreOrchestrator In(string state)
    {
        var (orchestrator, _) = Started();
        switch (state)
        {
            case "starting":
                orchestrator.Handle(new LaunchApp("netflix"));
                break;
            case "foreground":
                Foreground(orchestrator, "netflix");
                break;
            case "background":
                Background(orchestrator, "netflix");
                break;
            case "stopping":
                Background(orchestrator, "netflix");
                orchestrator.Handle(new CloseApp("netflix"));
                break;
            case "failed":
                Foreground(orchestrator, "netflix");
                orchestrator.Handle(new CdpLost("netflix"));
                break;
        }

        return orchestrator;
    }

    /// <summary>Wynik równy <see cref="OrchestratorResult.None"/>: <c>Handle</c> buduje nową instancję, więc liczą się pola.</summary>
    private static void AssertNone(OrchestratorResult result)
    {
        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
        Assert.Empty(result.WindowResultsLost);
        Assert.Null(result.Snapshot);
        Assert.Null(result.IgnoredIntent);
        Assert.Null(result.Foreground);
        Assert.Null(result.ForegroundSwitch);
        Assert.Null(result.ForegroundTransitionFailed);
        Assert.Null(result.BackResolved);
    }

    // Fakt `PageHelloAccepted` czyta tryb --smoke; tryb główny nie może się od niego zmienić.
    [Theory]
    [InlineData("notRunning", AppLifecycleState.NotRunning)]
    [InlineData("starting", AppLifecycleState.Starting)]
    [InlineData("foreground", AppLifecycleState.Foreground)]
    [InlineData("background", AppLifecycleState.Background)]
    [InlineData("stopping", AppLifecycleState.Stopping)]
    [InlineData("failed", AppLifecycleState.Failed)]
    public void Accepted_hello_changes_no_state_and_gives_no_commands(string state, AppLifecycleState expected)
    {
        var orchestrator = In(state);

        AssertNone(orchestrator.Handle(new PageHelloAccepted("netflix", new PageHello("netflix", "0.0.0", false))));
        AssertNone(orchestrator.Handle(new PageHelloAccepted("netflix", new PageHello("plex", "0.0.0", true))));

        Assert.Equal(expected, StateOf(orchestrator.Handle(new OrchestratorStarted()).Snapshot!, "netflix"));
    }

    // Fakty `PageScreenReported`, `PageMediaReported`, `BrowserVersionConfirmed` i `PageActionAnswered` czyta tryb --smoke (story 7.23, ticket 11.8); tryb główny nie może się od nich zmienić.
    [Theory]
    [InlineData("notRunning", AppLifecycleState.NotRunning)]
    [InlineData("starting", AppLifecycleState.Starting)]
    [InlineData("foreground", AppLifecycleState.Foreground)]
    [InlineData("background", AppLifecycleState.Background)]
    [InlineData("stopping", AppLifecycleState.Stopping)]
    [InlineData("failed", AppLifecycleState.Failed)]
    public void Screen_and_media_facts_change_no_state_and_give_no_commands(string state, AppLifecycleState expected)
    {
        var withFacts = In(state);
        var without = In(state);

        AssertNone(withFacts.Handle(new PageScreenReported("netflix", new PageScreen(PageScreenName.Watch, false))));
        AssertNone(withFacts.Handle(new PageScreenReported("netflix", new PageScreen(PageScreenName.Limit, true))));
        AssertNone(withFacts.Handle(new PageScreenReported("plex", new PageScreen(PageScreenName.Browse, true))));
        AssertNone(withFacts.Handle(new PageMediaReported("netflix", new PageMedia(1080, "com.microsoft.playready.recommendation"))));
        AssertNone(withFacts.Handle(new PageMediaReported("netflix", new PageMedia(0, null))));
        AssertNone(withFacts.Handle(new PageMediaReported("netflix", new PageMedia(800, "com.microsoft.playready.recommendation", 1920))));
        AssertNone(withFacts.Handle(new BrowserVersionConfirmed("netflix", "156.0.4314.42", "157.0.1.2", Mismatch: true)));
        AssertNone(withFacts.Handle(new BrowserVersionConfirmed("netflix", null, null, Mismatch: false)));
        AssertNone(withFacts.Handle(new PageActionAnswered("netflix", 7, PageActionTarget.None)));
        AssertNone(withFacts.Handle(new PageActionAnswered("netflix", 8, PageActionTarget.Card)));

        // Następny krok ma te same komendy z tymi samymi `cmdId` i ten sam snapshot co bez faktów, więc fakty niczego nie dołożyły.
        var a = without.Handle(new OrchestratorStarted());
        var b = withFacts.Handle(new OrchestratorStarted());
        Assert.Equal(a.Commands.Select(ContractJson.SerializeEnvelope), b.Commands.Select(ContractJson.SerializeEnvelope));
        Assert.Equal(ContractJson.Serialize(a.Snapshot!), ContractJson.Serialize(b.Snapshot!));
        Assert.Equal(expected, StateOf(b.Snapshot!, "netflix"));

        var next = new SystemResumed("PBT_APMRESUMEAUTOMATIC");
        Assert.Equal(without.Handle(next).Commands.Select(ContractJson.SerializeEnvelope), withFacts.Handle(next).Commands.Select(ContractJson.SerializeEnvelope));
    }

    private static AppSnapshot Netflix(OrchestratorResult result) => Netflix(Assert.IsType<ShellSnapshot>(result.Snapshot));

    private static AppSnapshot Netflix(ShellSnapshot snapshot) => snapshot.Apps.Single(app => app.AppId == "netflix");

    /// <summary>Bieżący tytuł: <c>OrchestratorStarted</c> zawsze daje snapshot i nie zmienia stanu aplikacji, ale zużywa <c>transitionId</c>, więc tylko na końcu testu.</summary>
    private static string? CurrentTitle(CoreOrchestrator orchestrator) => Netflix(orchestrator.Handle(new OrchestratorStarted())).ContentTitle;

    /// <summary>Home z pierwszego planu z <paramref name="title"/> z faktu: krok z <see cref="SendPagePause"/>, bez odpowiedzi strony.</summary>
    private static (CoreOrchestrator Orchestrator, OrchestratorResult Home) LeavingWith(string? title)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        orchestrator.Handle(Reported(title));
        return (orchestrator, orchestrator.Handle(new ContractAction(ActionKind.Home, ActionPhase.Press, ActionSource.Remote, 1)));
    }

    [Theory]
    [MemberData(nameof(LiveStates))]
    public void Fact_in_a_live_state_gives_no_commands_and_keeps_the_state(string state)
    {
        var withFact = In(state);
        var without = In(state);

        var result = withFact.Handle(Reported());

        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
        Assert.Equal(Enum.Parse<AppLifecycleState>(state, ignoreCase: true), Netflix(result).State);

        // Następny krok ma te same komendy z tymi samymi `cmdId`, więc fakt niczego nie dołożył. Snapshot różni się tytułem i `rev`.
        var next = new SystemResumed("PBT_APMRESUMEAUTOMATIC");
        Assert.Equal(
            without.Handle(next).Commands.Select(ContractJson.SerializeEnvelope),
            withFact.Handle(next).Commands.Select(ContractJson.SerializeEnvelope));
    }

    [Theory]
    [MemberData(nameof(LateStates))]
    public void Late_fact_leaves_the_next_step_identical(string state)
    {
        var withFact = In(state);
        var without = In(state);

        var result = withFact.Handle(Reported());

        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);

        // Ten sam `rev`, stan, tytuł i te same `cmdId`, więc fakt niczego nie dołożył.
        var next = new SystemResumed("PBT_APMRESUMEAUTOMATIC");
        var expected = without.Handle(next);
        var after = withFact.Handle(next);
        Assert.Equal(ContractJson.Serialize(expected.Snapshot), ContractJson.Serialize(after.Snapshot));
        Assert.Equal(expected.Commands.Select(ContractJson.SerializeEnvelope), after.Commands.Select(ContractJson.SerializeEnvelope));
    }

    [Fact]
    public void First_title_gives_a_snapshot_with_it_and_keeps_the_state()
    {
        var (orchestrator, _) = Started();
        var before = Foreground(orchestrator, "netflix");

        var result = orchestrator.Handle(Reported(X));

        Assert.Empty(result.Commands);
        var snapshot = Assert.IsType<ShellSnapshot>(result.Snapshot);
        Assert.Equal(before.Rev + 1, snapshot.Rev);
        Assert.Equal(X, Netflix(snapshot).ContentTitle);
        Assert.Equal(AppLifecycleState.Foreground, Netflix(snapshot).State);
        Assert.Equal(before.FocusRequest, snapshot.FocusRequest);
    }

    [Fact]
    public void The_rhythm_with_the_same_title_gives_none_and_does_not_raise_rev()
    {
        var orchestrator = In("foreground");
        var first = Assert.IsType<ShellSnapshot>(orchestrator.Handle(Reported(X)).Snapshot);

        AssertNone(orchestrator.Handle(Reported(X)));
        AssertNone(orchestrator.Handle(Reported(X, state: PagePlaybackState.Paused)));

        var other = Assert.IsType<ShellSnapshot>(orchestrator.Handle(Reported(Y)).Snapshot);
        Assert.Equal(first.Rev + 1, other.Rev);
    }

    [Fact]
    public void Another_title_gives_a_snapshot_with_it()
    {
        var orchestrator = In("foreground");
        orchestrator.Handle(Reported(X));

        Assert.Equal(Y, Netflix(orchestrator.Handle(Reported(Y))).ContentTitle);
    }

    [Fact]
    public void Fact_without_a_title_forgets_the_previous_one()
    {
        var orchestrator = In("foreground");
        orchestrator.Handle(Reported(X));

        Assert.Null(Netflix(orchestrator.Handle(Reported(null))).ContentTitle);
    }

    [Fact]
    public void Fact_without_a_title_and_without_a_previous_one_gives_none()
    {
        AssertNone(In("foreground").Handle(Reported(null)));
    }

    [Theory]
    [InlineData(PagePlaybackState.Playing)]
    [InlineData(PagePlaybackState.Paused)]
    [InlineData(PagePlaybackState.Ended)]
    [InlineData(PagePlaybackState.Error)]
    public void The_title_comes_from_a_fact_in_any_player_state(PagePlaybackState state)
    {
        Assert.Equal(X, Netflix(In("foreground").Handle(Reported(X, state: state))).ContentTitle);
    }

    [Fact]
    public void Home_from_watch_keeps_the_title_through_a_pause_with_a_position()
    {
        var (orchestrator, home) = LeavingWith(X);

        Assert.Equal(X, Netflix(home).ContentTitle);
        Assert.Equal(AppLifecycleState.Background, Netflix(home).State);

        var answer = ConfirmPause(orchestrator, home);

        Assert.Null(answer.Snapshot);
        Assert.Equal(X, CurrentTitle(orchestrator));
    }

    [Fact]
    public void Fact_in_the_background_is_taken()
    {
        var orchestrator = In("background");

        var result = orchestrator.Handle(Reported(X, state: PagePlaybackState.Paused));

        Assert.Empty(result.Commands);
        Assert.Equal(X, Netflix(result).ContentTitle);
        Assert.Equal(AppLifecycleState.Background, Netflix(result).State);
    }

    [Fact]
    public void Going_back_to_the_foreground_keeps_the_title()
    {
        var (orchestrator, home) = LeavingWith(X);
        ConfirmPause(orchestrator, home);

        var back = orchestrator.Handle(new LaunchApp("netflix"));

        Assert.Equal(AppLifecycleState.Foreground, Netflix(back).State);
        Assert.Equal(X, Netflix(back).ContentTitle);
    }

    [Fact]
    public void Pause_answer_without_a_position_forgets_the_title_and_still_releases_the_leave()
    {
        var (orchestrator, home) = LeavingWith(X);
        var pause = home.Commands.OfType<SendPagePause>().Single();

        var answer = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, null));

        Assert.Null(Netflix(answer).ContentTitle);
        Assert.Equal(PauseOutcome.Paused, answer.PauseResolved?.Outcome);
        Assert.Contains(answer.Commands, command => command is MuteProcessTree);
    }

    [Fact]
    public void Late_pause_answer_without_a_position_forgets_the_title_too()
    {
        var (orchestrator, home) = LeavingWith(X);
        var pause = home.Commands.OfType<SendPagePause>().Single();
        ConfirmPause(orchestrator, home);

        var late = orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, null));

        Assert.Null(Netflix(late).ContentTitle);
        Assert.Equal(PauseOutcome.StaleAnswer, late.PauseResolved?.Outcome);
    }

    [Fact]
    public void Pause_answer_without_a_position_and_without_a_title_gives_no_snapshot()
    {
        var (orchestrator, home) = LeavingWith(null);
        var pause = home.Commands.OfType<SendPagePause>().Single();

        Assert.Null(orchestrator.Handle(new PagePauseAnswered("netflix", pause.CmdId, true, null)).Snapshot);
    }

    [Fact]
    public void New_session_in_the_foreground_forgets_the_title_with_no_commands()
    {
        var orchestrator = In("foreground");
        orchestrator.Handle(Reported(X));

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.Empty(ready.Commands);
        Assert.Null(Netflix(ready).ContentTitle);
        AssertNone(orchestrator.Handle(new PageSessionReady("netflix")));
    }

    [Fact]
    public void New_session_in_the_background_forgets_the_title_and_still_sends_pause()
    {
        var (orchestrator, home) = LeavingWith(X);
        ConfirmPause(orchestrator, home);

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.IsType<SendPagePause>(Assert.Single(ready.Commands));
        Assert.Null(Netflix(ready).ContentTitle);

        var again = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.IsType<SendPagePause>(Assert.Single(again.Commands));
        Assert.Null(again.Snapshot);
    }

    // Znane ograniczenie AD-7: treść stoi na pauzie w tym samym dokumencie, więc po wybudzeniu nowy fakt nie przychodzi i linia zostaje bez tytułu.
    [Fact]
    public void Wake_in_the_background_forgets_the_title_on_session_ready_and_still_sends_pause()
    {
        var (orchestrator, home) = LeavingWith(X);
        ConfirmPause(orchestrator, home);

        var resumed = orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        Assert.Equal(X, Netflix(resumed).ContentTitle);

        var ready = orchestrator.Handle(new PageSessionReady("netflix"));

        Assert.IsType<SendPagePause>(Assert.Single(ready.Commands));
        Assert.Null(Netflix(ready).ContentTitle);
    }

    [Fact]
    public void New_session_of_another_app_keeps_the_title()
    {
        var orchestrator = In("foreground");
        orchestrator.Handle(Reported(X));

        AssertNone(orchestrator.Handle(new PageSessionReady("plex")));
        AssertNone(orchestrator.Handle(new PageSessionReady("nie-ma-takiej")));
        Assert.Equal(X, CurrentTitle(orchestrator));
    }

    [Fact]
    public void Close_forgets_the_title_in_the_snapshot_of_that_step()
    {
        var (orchestrator, home) = LeavingWith(X);
        ConfirmPause(orchestrator, home);

        var close = orchestrator.Handle(new CloseApp("netflix"));

        Assert.Equal(AppLifecycleState.Stopping, Netflix(close).State);
        Assert.Null(Netflix(close).ContentTitle);
    }

    [Fact]
    public void Restart_stays_without_the_old_title_until_a_new_fact()
    {
        var (orchestrator, home) = LeavingWith(X);
        ConfirmPause(orchestrator, home);

        var restart = ConfirmClose(orchestrator, orchestrator.Handle(new RestartApp("netflix")));
        var stop = restart.Commands.OfType<StopApp>().Single();
        var starting = orchestrator.Handle(new CommandCompleted(stop.CmdId));

        Assert.Equal(AppLifecycleState.Starting, Netflix(starting).State);
        Assert.Null(Netflix(starting).ContentTitle);
    }

    [Fact]
    public void Failure_forgets_the_title_in_the_snapshot_of_that_step()
    {
        var orchestrator = In("foreground");
        orchestrator.Handle(Reported(X));

        var failed = orchestrator.Handle(new CdpLost("netflix"));

        Assert.Equal(AppLifecycleState.Failed, Netflix(failed).State);
        Assert.Null(Netflix(failed).ContentTitle);
    }

    [Fact]
    public void Process_exit_forgets_the_title_in_the_snapshot_of_that_step()
    {
        var orchestrator = In("background");
        orchestrator.Handle(Reported(X));

        var exited = orchestrator.Handle(new ProcessExited("netflix"));

        Assert.NotEqual(AppLifecycleState.Background, Netflix(exited).State);
        Assert.Null(Netflix(exited).ContentTitle);
    }

    [Theory]
    [MemberData(nameof(LateStates))]
    public void Late_fact_gives_none_and_takes_no_title(string state)
    {
        var orchestrator = In(state);

        AssertNone(orchestrator.Handle(Reported(X)));
        Assert.Null(CurrentTitle(orchestrator));
    }

    [Fact]
    public void Fact_of_an_unknown_app_gives_none()
    {
        var (orchestrator, _) = Started();

        AssertNone(orchestrator.Handle(Reported(X, "nie-ma-takiej")));
    }

    [Fact]
    public void Fact_of_another_app_does_not_touch_this_tile()
    {
        var (orchestrator, _) = StartedWith(TwoWebAndMoonlight());
        Background(orchestrator, "netflix");
        orchestrator.Handle(Reported(X));
        Foreground(orchestrator, "plex-web", 0x2B3C);

        var snapshot = Assert.IsType<ShellSnapshot>(orchestrator.Handle(Reported(Y, "plex-web")).Snapshot);

        var netflix = Netflix(snapshot);
        var plex = snapshot.Apps.Single(app => app.AppId == "plex-web");
        Assert.Equal(AppLifecycleState.Background, netflix.State);
        Assert.Equal(X, netflix.ContentTitle);
        Assert.Equal(AppLifecycleState.Foreground, plex.State);
        Assert.Equal(Y, plex.ContentTitle);
    }

    [Fact]
    public void Fact_while_starting_is_taken_and_stays_after_the_window_comes()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));

        var fact = orchestrator.Handle(Reported(X));

        Assert.Empty(fact.Commands);
        Assert.Equal(AppLifecycleState.Starting, Netflix(fact).State);
        Assert.Equal(X, Netflix(fact).ContentTitle);

        var attached = orchestrator.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        Assert.Equal(AppLifecycleState.Foreground, Netflix(attached).State);
        Assert.Equal(X, Netflix(attached).ContentTitle);
    }

    [Fact]
    public void Adoption_has_no_title_until_a_fact()
    {
        var (orchestrator, _) = Started();

        var adopted = orchestrator.Handle(new AppWindowAttached("netflix", 0x1A2B, 4321, Adopted: false));

        Assert.Equal(AppLifecycleState.Background, Netflix(adopted).State);
        Assert.Null(Netflix(adopted).ContentTitle);
    }
}
