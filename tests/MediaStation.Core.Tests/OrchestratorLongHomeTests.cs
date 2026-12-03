using MediaStation.Core.Contracts;
using MediaStation.Core.Orchestrator;
using static MediaStation.Core.Tests.OrchestratorTestSupport;
using CoreOrchestrator = MediaStation.Core.Orchestrator.Orchestrator;

namespace MediaStation.Core.Tests;

/// <summary>
/// AD-8, "Długi Home = klawisz Windows" (ticket backlog-29): <c>home</c> with <c>phase: long</c> gives exactly one
/// <see cref="SendKey"/> with VK_LWIN and nothing else, in every state of the Orchestrator. <c>home</c> with
/// <c>phase: press</c> works as before.
/// </summary>
public class OrchestratorLongHomeTests
{
    private const int WindowsKeyVk = 0x5B;

    private static Action Home(ActionPhase phase) => new(ActionKind.Home, phase, ActionSource.Remote, 7);

    /// <summary>The Orchestrator in one state of the matrix row "Orchestrator <c>home</c> <c>long</c>".</summary>
    private static CoreOrchestrator Build(string state)
    {
        switch (state)
        {
            case "shell":
                return Started().Orchestrator;
            case "web-foreground":
            {
                var (orchestrator, _) = Started();
                Foreground(orchestrator, "netflix");
                return orchestrator;
            }

            case "moonlight-foreground":
            {
                var (orchestrator, _) = StartedWith(WebMoonlightAndNative());
                Foreground(orchestrator, "moonlight-pc");
                return orchestrator;
            }

            case "osk-over-web":
            {
                var (orchestrator, _) = Started();
                Foreground(orchestrator, "netflix");
                var opened = orchestrator.Handle(new PageTextFocusReported("netflix", true));
                Assert.Equal(OskTraceKind.Opened, opened.Osk!.Kind);
                return orchestrator;
            }

            case "starting":
            {
                var (orchestrator, _) = Started();
                orchestrator.Handle(new LaunchApp("netflix"));
                return orchestrator;
            }

            case "web-leaving":
            {
                // Home from the foreground: the page has not answered `pause` yet, so the exit waits for it.
                var (orchestrator, _) = Started();
                Foreground(orchestrator, "netflix");
                var leave = orchestrator.Handle(Home(ActionPhase.Press));
                Assert.Single(leave.Commands.OfType<SendPagePause>());
                return orchestrator;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, null);
        }
    }

    [Theory]
    [InlineData("shell")]
    [InlineData("web-foreground")]
    [InlineData("moonlight-foreground")]
    [InlineData("osk-over-web")]
    [InlineData("starting")]
    [InlineData("web-leaving")]
    public void Long_home_sends_only_the_windows_key(string state)
    {
        var orchestrator = Build(state);

        var result = orchestrator.Handle(Home(ActionPhase.Long));

        var key = Assert.IsType<SendKey>(Assert.Single(result.Commands));
        Assert.Equal(WindowsKeyVk, key.Vk);
        Assert.Null(result.Snapshot);
        Assert.Empty(result.Actions);
        Assert.Null(result.Osk);
    }

    [Theory]
    [InlineData("shell")]
    [InlineData("web-foreground")]
    [InlineData("moonlight-foreground")]
    [InlineData("osk-over-web")]
    [InlineData("starting")]
    [InlineData("web-leaving")]
    public void Long_home_changes_no_state_so_the_next_press_acts_as_on_an_untouched_orchestrator(string state)
    {
        var touched = Build(state);
        var untouched = Build(state);

        touched.Handle(Home(ActionPhase.Long));
        var afterLong = touched.Handle(Home(ActionPhase.Press));
        var reference = untouched.Handle(Home(ActionPhase.Press));

        Assert.Equal(reference.Commands.Select(command => command.GetType()), afterLong.Commands.Select(command => command.GetType()));
        Assert.Equal(reference.Snapshot is null, afterLong.Snapshot is null);
        Assert.Equal(reference.Actions.Count, afterLong.Actions.Count);
        Assert.Equal(reference.Osk?.Kind, afterLong.Osk?.Kind);
    }

    [Fact]
    public void Two_long_homes_give_two_windows_keys_with_different_command_ids()
    {
        var (orchestrator, _) = Started();

        var first = Assert.IsType<SendKey>(Assert.Single(orchestrator.Handle(Home(ActionPhase.Long)).Commands));
        var second = Assert.IsType<SendKey>(Assert.Single(orchestrator.Handle(Home(ActionPhase.Long)).Commands));

        Assert.NotEqual(first.CmdId, second.CmdId);
    }

    [Fact]
    public void Home_press_in_shell_still_shows_the_shell_and_forwards_the_action()
    {
        var (orchestrator, _) = Started();

        var result = orchestrator.Handle(Home(ActionPhase.Press));

        Assert.Contains(result.Commands, command => command is ShowShell);
        Assert.DoesNotContain(result.Commands, command => command is SendKey);
        Assert.Equal(ActionKind.Home, Assert.Single(result.Actions).Kind);
        Assert.Equal(ActionPhase.Press, result.Actions[0].Phase);
    }
}
