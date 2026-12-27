using MediaStation.Core.Contracts;
using static MediaStation.Core.Tests.OrchestratorTestSupport;

namespace MediaStation.Core.Tests;

/// <summary>Routing Actions do Shell wg trybu wejścia Orchestratora (AD-8) i Home zawsze przekazywany.</summary>
public class OrchestratorActionTests
{
    private static Action Act(ActionKind kind, ActionPhase phase = ActionPhase.Press) =>
        new(kind, phase, ActionSource.Keyboard, 5);

    [Theory]
    [InlineData(ActionKind.Up, ActionPhase.Press)]
    [InlineData(ActionKind.Down, ActionPhase.Repeat)]
    [InlineData(ActionKind.Left, ActionPhase.Press)]
    [InlineData(ActionKind.Right, ActionPhase.Repeat)]
    [InlineData(ActionKind.Ok, ActionPhase.Press)]
    [InlineData(ActionKind.Ok, ActionPhase.Long)]
    [InlineData(ActionKind.Back, ActionPhase.Press)]
    public void Shell_mode_forwards_navigation_actions(ActionKind kind, ActionPhase phase)
    {
        var (orchestrator, _) = Started();
        var action = Act(kind, phase);

        var result = orchestrator.Handle(action);

        Assert.Equal([action], result.Actions);
        Assert.Empty(result.Commands);
        Assert.Null(result.Snapshot);
    }

    [Theory]
    [InlineData(ActionKind.Ok, ActionPhase.Repeat)]
    [InlineData(ActionKind.Left, ActionPhase.Long)]
    [InlineData(ActionKind.Back, ActionPhase.Repeat)]
    [InlineData(ActionKind.Back, ActionPhase.Long)]
    [InlineData(ActionKind.Keyboard, ActionPhase.Press)]
    public void Shell_mode_drops_other_actions(ActionKind kind, ActionPhase phase)
    {
        var (orchestrator, _) = Started();

        Assert.Empty(orchestrator.Handle(Act(kind, phase)).Actions);
    }

    [Theory]
    [InlineData(ActionKind.Up)]
    [InlineData(ActionKind.Right)]
    [InlineData(ActionKind.Ok)]
    [InlineData(ActionKind.Back)]
    public void App_mode_forwards_nothing(ActionKind kind)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        Assert.Empty(orchestrator.Handle(Act(kind)).Actions);
    }

    [Fact]
    public void Mode_returns_to_shell_after_home()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        var home = Act(ActionKind.Home);

        var homeResult = orchestrator.Handle(home);
        var right = Act(ActionKind.Right);

        Assert.Equal([home with { FromAppId = "netflix" }], homeResult.Actions);
        Assert.Equal([right], orchestrator.Handle(right).Actions);
    }

    [Fact]
    public void Mode_returns_to_shell_after_foreground_app_fails()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        Assert.Empty(orchestrator.Handle(Act(ActionKind.Left)).Actions);

        orchestrator.Handle(new ProcessExited("netflix"));

        var left = Act(ActionKind.Left);
        Assert.Equal([left], orchestrator.Handle(left).Actions);
    }

    [Fact]
    public void App_mode_after_resume_from_background_forwards_nothing()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        orchestrator.Handle(Act(ActionKind.Home));
        orchestrator.Handle(new LaunchApp("netflix"));

        Assert.Empty(orchestrator.Handle(Act(ActionKind.Right)).Actions);
    }

    [Fact]
    public void Wake_with_foreground_app_returns_mode_to_shell()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        orchestrator.Handle(new SystemResumed("PBT_APMRESUMEAUTOMATIC"));

        var right = Act(ActionKind.Right);
        Assert.Equal([right], orchestrator.Handle(right).Actions);
    }

    [Fact]
    public void Home_is_always_forwarded_even_when_nothing_changed()
    {
        var (orchestrator, _) = Started();
        var home = Act(ActionKind.Home);

        var result = orchestrator.Handle(home);

        Assert.Equal([home], result.Actions);
        Assert.IsType<ShowShell>(Assert.Single(result.Commands));
    }

    [Fact]
    public void Home_from_foreground_keeps_commands_snapshot_and_forwards_action()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        var home = Act(ActionKind.Home);

        var result = orchestrator.Handle(home);

        Assert.Equal(4, result.Commands.Count);
        Assert.NotNull(result.Snapshot);
        Assert.Equal([home with { FromAppId = "netflix" }], result.Actions);
    }

    // ── Strona aplikacji `web` (AD-7, AD-8) ───────────────────────────────────

    [Theory]
    [InlineData(ActionKind.Up, ActionPhase.Press, PageActionKey.Up)]
    [InlineData(ActionKind.Up, ActionPhase.Repeat, PageActionKey.Up)]
    [InlineData(ActionKind.Down, ActionPhase.Press, PageActionKey.Down)]
    [InlineData(ActionKind.Down, ActionPhase.Repeat, PageActionKey.Down)]
    [InlineData(ActionKind.Left, ActionPhase.Press, PageActionKey.Left)]
    [InlineData(ActionKind.Left, ActionPhase.Repeat, PageActionKey.Left)]
    [InlineData(ActionKind.Right, ActionPhase.Press, PageActionKey.Right)]
    [InlineData(ActionKind.Right, ActionPhase.Repeat, PageActionKey.Right)]
    [InlineData(ActionKind.Ok, ActionPhase.Press, PageActionKey.Ok)]
    public void Web_foreground_sends_one_page_action_without_shell_actions_or_snapshot(ActionKind kind, ActionPhase phase, PageActionKey key)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        var result = orchestrator.Handle(Act(kind, phase));

        var send = Assert.IsType<SendPageAction>(Assert.Single(result.Commands));
        Assert.Equal("netflix", send.AppId);
        Assert.Equal(key, send.Key);
        Assert.Equal(phase == ActionPhase.Repeat, send.Repeat);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void Each_page_action_has_its_own_cmd_id()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        var first = Assert.IsType<SendPageAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up)).Commands));
        var second = Assert.IsType<SendPageAction>(Assert.Single(orchestrator.Handle(Act(ActionKind.Up, ActionPhase.Repeat)).Commands));

        Assert.True(second.CmdId > first.CmdId);
    }

    [Theory]
    [InlineData(ActionKind.Ok, ActionPhase.Long)]
    [InlineData(ActionKind.Ok, ActionPhase.Repeat)]
    [InlineData(ActionKind.Left, ActionPhase.Long)]
    [InlineData(ActionKind.Back, ActionPhase.Long)]
    public void Web_foreground_sends_nothing_for_other_actions(ActionKind kind, ActionPhase phase)
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");

        var result = orchestrator.Handle(Act(kind, phase));

        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public void Home_from_web_foreground_works_as_before_and_is_not_a_page_action()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "netflix");
        var home = Act(ActionKind.Home);

        var result = orchestrator.Handle(home);

        Assert.DoesNotContain(result.Commands, command => command is SendPageAction);
        Assert.Equal(AppLifecycleState.Background, StateOf(result.Snapshot!, "netflix"));
        Assert.Equal([home with { FromAppId = "netflix" }], result.Actions);
    }

    [Fact]
    public void Shell_mode_sends_no_page_action()
    {
        var (orchestrator, _) = Started();
        var up = Act(ActionKind.Up);

        var result = orchestrator.Handle(up);

        Assert.Empty(result.Commands);
        Assert.Equal([up], result.Actions);
    }

    [Fact]
    public void Web_app_in_background_gets_no_page_action_and_shell_gets_the_action()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        var up = Act(ActionKind.Up);

        var result = orchestrator.Handle(up);

        Assert.DoesNotContain(result.Commands, command => command is SendPageAction);
        Assert.Equal([up], result.Actions);
    }

    [Fact]
    public void Web_app_while_starting_gets_no_page_action_and_shell_gets_the_action()
    {
        var (orchestrator, _) = Started();
        orchestrator.Handle(new LaunchApp("netflix"));
        var up = Act(ActionKind.Up);

        var result = orchestrator.Handle(up);

        Assert.DoesNotContain(result.Commands, command => command is SendPageAction);
        Assert.Equal([up], result.Actions);
    }

    [Fact]
    public void Native_foreground_gets_no_page_action()
    {
        var (orchestrator, _) = Started();
        Foreground(orchestrator, "plex");

        var result = orchestrator.Handle(Act(ActionKind.Up));

        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
    }

    [Fact]
    public void Moonlight_foreground_gets_no_page_action()
    {
        var (orchestrator, _) = StartedWith(WebAndMoonlight());
        Foreground(orchestrator, "moonlight-pc");

        var result = orchestrator.Handle(Act(ActionKind.Ok));

        Assert.Empty(result.Commands);
        Assert.Empty(result.Actions);
    }

    [Fact]
    public void Web_foreground_after_resume_from_background_sends_page_action_again()
    {
        var (orchestrator, _) = Started();
        Background(orchestrator, "netflix");
        orchestrator.Handle(new LaunchApp("netflix"));

        var result = orchestrator.Handle(Act(ActionKind.Right));

        var send = Assert.IsType<SendPageAction>(Assert.Single(result.Commands));
        Assert.Equal(PageActionKey.Right, send.Key);
    }

    [Fact]
    public void Snapshot_carries_title_from_apps_json()
    {
        var (_, started) = Started();

        Assert.Equal(["Netflix", "Plex"], started.Apps.Select(app => app.Title));
    }
}
