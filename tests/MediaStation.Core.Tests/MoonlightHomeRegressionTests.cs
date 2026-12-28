using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using MediaStation.App.Config;
using MediaStation.App.Hosts;
using MediaStation.Core.Config;
using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace MediaStation.Core.Tests;

/// <summary>
/// INV-5: a home with the <c>apps.json</c> of version 0.3.0 and no reader of the Moonlight store has the snapshot that it had before the computers. The
/// fixture <c>home-before-3.2/snapshot.json</c> comes from the code of commit <c>5dafeba8</c>, so a change of this code cannot change it.
/// </summary>
public sealed class MoonlightHomeRegressionTests : IDisposable
{
    private readonly string _config = Directory.CreateTempSubdirectory("ms-before-computers-").FullName;
    private readonly FakeTimeProvider _time = new(OrchestratorTestSupport.T0);

    public void Dispose() => Directory.Delete(_config, recursive: true);

    [Fact]
    public void The_home_screen_of_a_home_without_computers_is_the_same_as_before()
    {
        var orchestrator = Start(out var started);
        var before = JsonNode.Parse(File.ReadAllText(Fixture("home-before-3.2", "snapshot.json")))!;

        AssertSameHome(before, started.Snapshot!);

        var read = Assert.Single(started.Commands.OfType<ReadMoonlightStore>());
        var answered = orchestrator.Handle(new MoonlightStoreRead(read.CmdId, MoonlightStoreStatus.NoReader, null, []));
        Assert.Null(answered.Snapshot);
        Assert.Empty(answered.Commands);
    }

    [Fact]
    public void A_home_without_computers_sends_no_question_and_sets_no_round_timer()
    {
        var orchestrator = Start(out var started);
        var read = Assert.Single(started.Commands.OfType<ReadMoonlightStore>());
        orchestrator.Handle(new MoonlightStoreRead(read.CmdId, MoonlightStoreStatus.NoReader, null, []));

        var shown = orchestrator.Handle(new ViewChanged(ShellView.Home, AppCategory.Game));
        _time.Advance(TimeSpan.FromSeconds(60));
        var later = orchestrator.Handle(new TimerElapsed(MoonlightPolicy.TimerId));

        foreach (var result in new[] { shown, later })
        {
            Assert.DoesNotContain(result.Commands, command => command is AskMoonlightComputers);
            Assert.DoesNotContain(result.Commands, command => command is ScheduleTimer { TimerId: MoonlightPolicy.TimerId });
            Assert.Null(result.Snapshot);
        }
    }

    private Core.Orchestrator.Orchestrator Start(out OrchestratorResult started)
    {
        foreach (var file in Directory.GetFiles(Fixture("config-v0.3.0")))
        {
            File.Copy(file, Path.Combine(_config, Path.GetFileName(file)));
        }

        var config = ConfigLoader.Load(_config, new RecordingLog()).Result.Config!;
        var orchestrator = HostSelection.CreateOrchestrator(config, _time, foregroundLookup: null);
        started = orchestrator.Handle(new OrchestratorStarted());
        return orchestrator;
    }

    private static void AssertSameHome(JsonNode before, ShellSnapshot snapshot)
    {
        var now = JsonNode.Parse(ContractJson.Serialize(snapshot))!;
        OrchestratorTestSupport.RemoveEmptyComputerMembers(now);
        OrchestratorTestSupport.RemoveNullConfigRecovery(now);
        // Ticket 3.6 gave the focus request a game, which a home without computers never names.
        var focus = now["focusRequest"]!.AsObject();
        Assert.True(focus.ContainsKey("gameId"));
        Assert.Null(focus["gameId"]);
        focus.Remove("gameId");
        Assert.True(JsonNode.DeepEquals(before, now), now.ToJsonString());
    }

    private static string Fixture(params string[] parts) =>
        Path.Combine([EffectiveInputMapTests.RepoRoot(), "tests", "fixtures", .. parts]);
}
