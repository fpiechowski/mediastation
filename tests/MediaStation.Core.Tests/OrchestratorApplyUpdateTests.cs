using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>Ticket 11.11: a request to switch versions becomes one <see cref="ApplyUpdate"/> command in every state, and nothing else changes (AD-3, AD-17).</summary>
public class OrchestratorApplyUpdateTests
{
    [Fact]
    public void A_request_at_the_home_screen_gives_one_apply_update_and_no_snapshot()
    {
        var (orchestrator, _) = Started();

        var result = orchestrator.Handle(new ApplyVersionRequested(@"C:\i\1.0.1"));

        var command = Assert.IsType<ApplyUpdate>(Assert.Single(result.Commands));
        Assert.Equal(@"C:\i\1.0.1", command.Path);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void A_request_with_an_app_in_the_foreground_gives_the_same_command_and_leaves_the_app_alone()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        var result = orchestrator.Handle(new ApplyVersionRequested(@"C:\i\1.0.1"));

        Assert.IsType<ApplyUpdate>(Assert.Single(result.Commands));
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void Every_request_gets_its_own_command_id()
    {
        var (orchestrator, _) = Started();

        var first = Assert.IsType<ApplyUpdate>(Assert.Single(orchestrator.Handle(new ApplyVersionRequested(@"C:\i\1.0.1")).Commands));
        var second = Assert.IsType<ApplyUpdate>(Assert.Single(orchestrator.Handle(new ApplyVersionRequested(@"C:\i\1.0.2")).Commands));

        Assert.True(second.CmdId > first.CmdId);
    }
}
