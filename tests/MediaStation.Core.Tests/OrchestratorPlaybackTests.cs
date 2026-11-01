using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>Fakt <c>playback</c> (AD-7): dociera do Orchestratora i w tym wpisie niczego nie zmienia.</summary>
public class OrchestratorPlaybackTests
{
    private static readonly PagePlayback Fact = new(PagePlaybackState.Playing, 1, 0, "Tytuł", PagePlaybackKind.Film, "1", null, null, null, null);

    private static PagePlaybackReported Reported(string appId = "netflix") => new(appId, Fact);

    public static TheoryData<string> LifecycleStates => ["notRunning", "starting", "foreground", "background", "stopping", "failed"];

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

    [Theory]
    [MemberData(nameof(LifecycleStates))]
    public void Fact_gives_none_in_every_state_of_the_app(string state)
    {
        var orchestrator = In(state);

        AssertNone(orchestrator.Handle(Reported()));
    }

    [Theory]
    [MemberData(nameof(LifecycleStates))]
    public void Fact_changes_no_state(string state)
    {
        var withFact = In(state);
        var without = In(state);

        withFact.Handle(Reported());

        // Następny krok ma ten sam `rev`, stan i komendy z tymi samymi `cmdId`, więc fakt niczego nie dołożył.
        var next = new SystemResumed("PBT_APMRESUMEAUTOMATIC");
        var after = withFact.Handle(next);
        var expected = without.Handle(next);
        Assert.Equal(ContractJson.Serialize(expected.Snapshot), ContractJson.Serialize(after.Snapshot));
        Assert.Equal(expected.Commands.Select(ContractJson.SerializeEnvelope), after.Commands.Select(ContractJson.SerializeEnvelope));
    }

    [Fact]
    public void Fact_of_an_unknown_app_gives_none()
    {
        var (orchestrator, _) = Started();

        AssertNone(orchestrator.Handle(Reported("nie-ma-takiej")));
    }
}
